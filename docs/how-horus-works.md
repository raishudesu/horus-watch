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

For the actual data at every step (the request, the stored row, the exact prompt sent to the model and its raw reply), see [From submission to verdict](data-flow.md).

Here is what happens when someone clicks **Investigate**:

0. **Sign in (once).** The web app sends the operator's username and password to `POST /api/v1/auth/token` and gets a JWT, valid for 8 hours. Every later call carries it as `Authorization: Bearer …`. A call without a valid token gets `401`, and the web app shows the login screen again.
1. **Browser → XAPI.** The web app sends `POST /api/v1/investigations` with `{ channel, content }`.
2. **XAPI checks the rate limit, then validates.** Each user may submit 10 investigations a minute; more gets `429` with a `Retry-After` header. The channel must be `Sms`, `Email` or `Url`. The content must not be empty and must be at most 20,000 characters. A bad request gets a `400` with per-field errors, and PAPI is never called.
3. **XAPI → PAPI.** XAPI forwards the request through its typed `ProcessApiClient`. This call is **never retried**, because it creates data and a retry could create a duplicate investigation.
4. **PAPI validates again.** It is its own trust boundary.
5. **PAPI saves and answers at once.** The submission is stored with status `Pending`, and the response is `202 Accepted` with `{ id, status: "Pending", riskLevel: null }` and a `Location` header. This takes well under a second; nobody waits for the model.
6. **A background worker analyses it.** `AnalysisWorker` in PAPI takes the oldest `Pending` row, runs extraction, rules and the model (see [How analysis is made](analysis.md)), stores the analysis as JSON with the overall risk level, and marks it `Completed`. If something unexpected fails, it marks it `Failed` with a reason instead.
   - The row stays locked (`FOR UPDATE SKIP LOCKED`) during the analysis, so two PAPI instances never analyse the same row.
   - If PAPI crashes mid-analysis, the lock is released and the row is still `Pending`, so it is picked up again after restart.
   - Investigations are analysed one at a time, oldest first. With the model on CPU, a burst of submissions forms a queue.
7. **The browser is told when it is done.** While the status is `Pending` it shows "Analysing". The worker publishes a "settled" event to Redis; XAPI pushes it over a server-sent event stream (`GET /api/v1/investigations/events`), and the browser then calls `GET /api/v1/investigations/{id}`. On every reconnect it re-reads anyway, so an event lost during an outage only delays the update. XAPI fetches PAPI's record and **reshapes** it:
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
- **Model settings** (header → Model): which model analyses run on, a suggestion based on the model host's memory and cores, live download progress, and removal of models no longer used. See [Changing the model](setup.md#changing-the-model).

## When things fail

| Failure | What happens |
|---|---|
| The model is down or still downloading | Analysis still completes using rules only, with `aiUnavailableReason` set. PAPI `/health/ready` reports `Degraded` (still HTTP 200) |
| PAPI is down | XAPI answers `503` with a ProblemDetails body that includes `traceId`. XAPI `/health/ready` reports `Unhealthy` |
| PostgreSQL is down | PAPI retries transient connection errors, then fails. PAPI `/health/ready` reports `Unhealthy`, and the browser gets a `503` from XAPI |
| Analysis throws unexpectedly | The submission is kept and marked `Failed` with `failureReason` |
| PAPI restarts during an analysis | The row is still `Pending` and is analysed again after the restart |
| Missing, expired or forged token | XAPI answers `401`; the web app signs out and shows the login screen |
| Too many logins (5 a minute per IP) or submissions (10 a minute per user) | XAPI answers `429` with `Retry-After` |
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
- **Authentication: one operator account.** XAPI checks the username and password from `.env` and issues its own HS256 JWTs, signed with `Auth__SigningKey`. Every `/api/v1` endpoint except login requires a valid token; health checks and API docs do not. PAPI has no authentication of its own and relies on staying inside the Docker network.
- **Sign-in can be switched off** with `Auth__Enabled=false`, for local use only. The web app then skips the login screen (it asks `GET /api/v1/auth/status`), and every endpoint is open.
- **Rate limits** at XAPI: logins per client IP (slows password guessing) and submissions per user (each one queues a model run).
- The web app keeps the token in `sessionStorage`. It is cleared when the tab closes, but any script running on the page could read it.
- **Not built yet: per-user accounts, audit log, data retention and redaction.** Everyone who signs in shares one account and sees every investigation. Submitted messages may contain personal data covered by the Data Privacy Act of 2012.
