# How HORUS works

HORUS is a scam investigation workstation. A person pastes a suspicious SMS, email or link. HORUS pulls out the phone numbers, emails, domains and links in it, checks them against fixed rules, and asks a self-hosted language model for its opinion. It then saves the investigation so it can be searched later.

Every finding points to the exact text that caused it. The AI's opinion is shown as a hypothesis, separate from the rule findings, and never replaces them.

## The five parts

```text
            Browser
               │
               ▼
   ┌───────────────────────┐
   │  horus-web-app        │  Vite + React. The investigation workspace.
   └───────────┬───────────┘
               │ HTTP /api/v1   (only public API)
               ▼
   ┌───────────────────────┐
   │  horus-backend-api    │  XAPI: Backend-for-Frontend. Owns no data.
   └───────────┬───────────┘
               │ HTTP /api/v1   (internal network only)
               ▼
   ┌───────────────────────┐
   │  horus-process-api    │  PAPI: business and orchestration layer.
   └─────┬───────────┬─────┘
         │           │
         ▼           ▼
 ┌──────────────┐ ┌──────────────────┐
 │ PostgreSQL   │ │ horus-ai-api     │  Ollama running a Qwen model.
 └──────────────┘ └──────────────────┘
```

| Part | Owns | Does not do |
|---|---|---|
| **horus-web-app** | The screens, built with shadcn/ui and organised as one slice per use case: create, search, and view an investigation | No business logic. It only calls XAPI |
| **horus-backend-api (XAPI)** | Receives browser requests, validates and shapes them, forwards them to PAPI through a typed HTTP client, and reshapes PAPI's responses into DTOs the UI can render directly | Owns no database, never talks to the model, holds no business rules |
| **horus-process-api (PAPI)** | Investigations: saving them, running the analysis pipeline, reading and searching them. Owns the database schema, migrations, and every read and write | Not reachable from the browser |
| **horus-ai-api** | The model runtime (Ollama) and the downloaded model weights | Has no authentication of its own, so it must stay on the internal network |
| **PostgreSQL** | The `investigations` table | — |

Why this split:

- **XAPI as a BFF** keeps browser concerns (CORS, the UI-friendly response shape, edge validation) out of the business layer. A different client, such as a mobile app or a partner API, could get its own BFF without touching PAPI.
- **PAPI as the only owner of data** means one service decides what an investigation is and how it is stored. Nothing else can bypass its rules.
- **The model sits behind an interface** (`IInferenceProvider`), so replacing Ollama or Qwen does not change the pipeline.

## Life of a submission

Here is what happens when someone clicks **Investigate**:

1. **Browser → XAPI.** The web app sends `POST /api/v1/investigations` with `{ channel, content }`.
2. **XAPI validates.** The channel must be `Sms`, `Email` or `Url`. The content must not be empty and must be at most 20,000 characters. A bad request gets a `400` with per-field errors, and PAPI is never called.
3. **XAPI → PAPI.** XAPI forwards the request through its typed `ProcessApiClient`. This call is **never retried**, because it creates data and a retry could create a duplicate investigation.
4. **PAPI validates again.** It is its own trust boundary.
5. **PAPI saves first.** The submission is stored with status `Pending` before any analysis, so evidence is never lost even if analysis crashes.
6. **PAPI analyses.** This is extraction, then rules, then the model. See [How analysis is made](analysis.md).
7. **PAPI completes.** It stores the analysis as JSON, sets the overall risk level, and marks the investigation `Completed`. If something unexpected fails, it marks it `Failed` with a reason instead.
8. **PAPI → XAPI → browser.** The response is `201 Created` with `{ id, status, riskLevel }`.
9. **The browser asks for details.** It calls `GET /api/v1/investigations/{id}`. XAPI fetches PAPI's record and **reshapes** it:
   - PAPI's nested `analysis` object is flattened into `indicators`, `ruleFindings` and `aiAssessment`.
   - Model codes become display text: `investment_fraud` becomes "Investment fraud" and `too_good_to_be_true` becomes "too good to be true".
   - The model name is combined into one label, such as "ollama · qwen3:4b".
   - A model outage is reported as `aiUnavailableReason`.

Searching history (`GET /api/v1/investigations?term=&channel=&limit=`) follows the same path. XAPI validates the query, PAPI runs the SQL, and XAPI maps the results.

## What the person sees

- **Risk badge**: High, Medium, Low, or **"No signals found"**. "No signals found" never means safe. New scams often have no prior reports and no matching rule.
- **Indicators**: each phone number, email, domain and link found, with its normalised form (for example, `0917 123 4567` becomes `+639171234567`).
- **Rule findings**: what matched, how severe it is, and a quote of the exact text that triggered it.
- **AI assessment**: category, tactics and a two-sentence summary, labelled as an unverified hypothesis. If the model was unavailable, the screen says so, and the rule findings stand on their own.

## When things fail

| Failure | What happens |
|---|---|
| The model is down or still downloading | Analysis still completes using rules only, with `aiUnavailableReason` set. PAPI `/health/ready` reports `Degraded` (still HTTP 200) |
| PAPI is down | XAPI answers `503` with a ProblemDetails body that includes `traceId`. XAPI `/health/ready` reports `Unhealthy` |
| PostgreSQL is down | PAPI retries transient connection errors, then fails. PAPI `/health/ready` reports `Unhealthy`, and the browser gets a `503` from XAPI |
| Analysis throws unexpectedly | The submission is kept and marked `Failed` with `failureReason` |
| Required configuration is missing or invalid | The service refuses to start and names the bad key, for example `AI:BaseUrl: must be an absolute http(s) URL` |

## Tracing a request

Every log line carries a W3C `TraceId`. The same id flows from XAPI to PAPI to Ollama through the `traceparent` header, and it appears in every error response as `traceId`. To follow one request across services, search all container logs for that id:

```bash
docker compose logs | grep <traceId>
```

Submitted content is never written to logs.

## Data model

PAPI owns one table, `investigations`:

| Column | Meaning |
|---|---|
| `id` | UUID v7 (time-ordered) |
| `channel` | `Sms`, `Email` or `Url` |
| `content` | The submitted text, kept as private evidence |
| `status` | `Pending`, `Completed` or `Failed` |
| `risk_level` | Overall risk: `Undetermined`, `Low`, `Medium` or `High` |
| `analysis` | The full analysis as `jsonb` (contract v1, see [analysis](analysis.md#the-analysis-record)) |
| `failure_reason` | Set only when status is `Failed` |
| `created_at`, `completed_at` | Timestamps (UTC) |

Writes go through EF Core and reads go through Dapper with hand-written, parameterised SQL. Both share one connection pool.

## Security model, as it stands

- Only the web app and XAPI publish ports. PAPI, PostgreSQL and Ollama are reachable only inside the Docker network.
- Submitted text is treated as hostile. See [prompt-injection defences](analysis.md#prompt-injection-defences).
- Secrets come only from `.env` or environment variables, and Compose refuses to start without the required ones.
- **Not built yet: login, rate limiting, audit log, data retention and redaction.** Until authentication exists, do not expose XAPI to the public internet. Submitted messages may contain personal data covered by the Data Privacy Act of 2012.
