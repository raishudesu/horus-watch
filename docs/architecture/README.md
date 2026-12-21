# HORUS — Architecture decisions

This page records how the code is organised and why. For the runtime picture, read [How HORUS works](../how-horus-works.md). For the pipeline, read [How analysis is made](../analysis.md).

Specs: [`initial-plan.md`](../prompts/initial-plan.md) and [`architecture.md`](../prompts/architecture.md). Where they conflict (Next.js + Supabase versus Vite + .NET 10 + Docker), **architecture.md wins**: it is the later, more specific document.

## Service boundaries

| Service | Role | Owns | Depends on |
|---|---|---|---|
| `horus-web-app` | UI | Screens | XAPI |
| `horus-backend-api` (**XAPI**) | Backend-for-Frontend | Edge validation, CORS, UI DTO shaping | PAPI only |
| `horus-process-api` (**PAPI**) | Business and orchestration layer | Investigations, the analysis pipeline, the database schema and migrations, all model communication | PostgreSQL, AI |
| `horus-ai-api` | Model runtime | Ollama, model weights volume | — |
| `Horus.BuildingBlocks` | Shared library | Cross-cutting infrastructure only, never business code | — |

Rules that keep the boundaries honest:

- **XAPI owns no data.** It has no database packages, no connection string and no migrations. It reaches PAPI only through `IProcessApiClient`.
- **PAPI is the only writer and reader of the database.** One service decides what an investigation is.
- **No shared contract assembly.** XAPI keeps its own copy of PAPI's wire records (`ProcessApi/ProcessApiContracts.cs`) and its own UI DTOs (each slice's `Response.cs`). Either side can change internals without breaking the other, as long as the wire contract holds.
- **XAPI never passes PAPI's shapes to the browser.** Its slices map wire records into UI DTOs. For example, GetInvestigation flattens `analysis` into `indicators`, `ruleFindings` and `aiAssessment`, and turns codes into display text.
- **The model sits behind `IInferenceProvider`** in PAPI. Neither XAPI nor the pipeline knows about Ollama.

### Trade-offs of the BFF split

- *Pro:* browser concerns stay out of the business layer, the public surface is small, and another client could get its own BFF.
- *Con:* one extra network hop and duplicated validation. Validation is duplicated on purpose: XAPI rejects bad input early, and PAPI still protects itself as its own trust boundary.
- *Con:* contract drift. A change to PAPI's wire shape must be mirrored in `ProcessApiContracts.cs`. XAPI's mapping tests and PAPI's API tests catch most drift.

## Code organisation (both .NET services)

**Vertical slices.** Each use case is one folder: `Features/<Capability>/<UseCase>/` holds `Command` or `Query`, `Handler`, `Endpoint`, `Validator` and `Response`, plus anything only that use case needs. For example, `CreateInvestigation/` in PAPI also holds `Analyzer`, `IndicatorExtractor` and `RiskRules`. Types shared within a capability sit one level up (`Features/Investigations/Investigation.cs`, `Analysis.cs`). There is no service layer spanning features and no generic repository.

**CQRS with MediatR 12.5.** This is the last Apache-2.0 release; 13+ needs a license key. In PAPI, commands write through EF Core and queries read through Dapper, using parameterised SQL that lives inside the query slice. In XAPI, handlers call the typed PAPI client and map the result.

**Validation pipeline.** FluentValidation validators are auto-registered from the assembly. `ValidationBehavior` runs them before every handler. `GlobalExceptionHandler` turns failures into RFC 7807 responses:

| Exception | Response |
|---|---|
| `ValidationException` | `400` ValidationProblem with per-field errors |
| `BadHttpRequestException` | its status code |
| `HttpRequestException`, Polly `ExecutionRejectedException` (timeout, open circuit) | `503` "A dependent service is unavailable" |
| anything else | `500` with no internals |

Every problem body includes `traceId`.

**EndpointBase (Template Method).** The sealed `MapEndpoint` maps the route, sets the operation name (the slice folder name), tag and summary, then calls the slice's `Configure` hook for response metadata. `EndpointRegistrationExtensions` finds concrete `IEndpoint` types by reflection, ordered by full name, and maps them under `/api/v1`. No endpoint is registered manually, and discovered endpoints appear in OpenAPI.

**Options with fail-fast.** `AddValidatedOptions<T, TValidator>(section)` binds a section, validates it with FluentValidation, and calls `ValidateOnStart()`. Errors name the key, for example `PAPI:BaseUrl: must be an absolute http(s) URL`. Nothing production-critical has a localhost default outside `appsettings.Development.json`.

**HTTP resilience.** `AddConfiguredResilience` wraps typed clients in the standard pipeline (retry, circuit breaker, per-attempt and total timeouts), driven by configuration. `retryUnsafeMethods: false` turns off retries for POST, PUT, PATCH and DELETE. XAPI uses it because `POST /investigations` persists data. PAPI → Ollama retries everything, because inference has no side effects.

**Observability.** Serilog writes readable console logs in Development and compact JSON elsewhere. ASP.NET Core and HttpClient propagate W3C `traceparent` from XAPI to PAPI to Ollama, and every log event carries `TraceId` and `SpanId`. Request logging records method, path, status and duration; health probes log at Verbose. Submitted content is never logged.

**Health.** `/health/live` checks only the process. `/health/ready` runs the checks tagged `ready`:

| Service | Ready checks |
|---|---|
| XAPI | PAPI reachable (Unhealthy without it) |
| PAPI | PostgreSQL (Unhealthy) and model available (**Degraded** only: rules still work without it) |

**API docs.** OpenAPI is served at `/openapi/v1.json` and Scalar at `/api-docs`, only when `ApiDocs:Enabled=true`.

## Code organisation (web app)

The web app follows the same vertical-slice rule as the services: **one folder per use case**, each holding its own API call, types and UI.

```text
apps/horus-web-app/src/
├── app/App.tsx                          Shell: layout, composes slices, owns only cross-slice state (selection, refresh)
├── features/investigations/
│   ├── model.ts                         Types shared by the capability (Channel, Status, RiskLevel)
│   ├── RiskBadge.tsx                    Component shared by the capability
├── features/auth/login/                 api.ts (POST /auth/token) + LoginForm.tsx
│   ├── create-investigation/            api.ts (POST) + CreateInvestigationForm.tsx
│   ├── get-investigation/               api.ts (GET by id, detail DTO types) + InvestigationDetail.tsx
│   └── search-investigations/           api.ts (GET list) + InvestigationHistory.tsx
├── shared/                              Cross-cutting, no business logic
│   ├── api/http.ts                      The only place that knows the API base URL, error format and auth header
│   ├── api/auth.ts                      Access-token store (sessionStorage) and the useAuthToken hook
│   ├── lib/format.ts
│   └── components/HorusEye.tsx
├── components/ui/                       shadcn/ui components (generated; do not hand-edit)
└── lib/utils.ts                         shadcn `cn()` helper
```

Rules:

- A slice imports only from its capability (`../model`, `../RiskBadge`), `shared/`, and `components/ui/`. **Slices never import from each other.** Coordination between slices goes through `App.tsx`, for example `onCreated` selects the new investigation and bumps the history's `refreshKey`.
- Each slice's `api.ts` mirrors exactly one XAPI endpoint and its DTO.
- **UI components come from shadcn/ui** (Radix primitives, `new-york` style): Button, Input, Textarea, Label, ToggleGroup, Card, Table, Badge, Alert, Skeleton, ScrollArea, Separator. Add more with `npx shadcn@latest add <name>` from `apps/horus-web-app` (`components.json` holds the settings).
- **Theme**: a minimal monochrome design system (after [bryl-minimal](https://github.com/bryllim/bryl-minimal-design)) defined once in `src/index.css`. A nine-step gray ramp is mapped onto the shadcn roles and re-mapped by `.dark` on `<html>`; the user picks light, dark or system (default), persisted by `src/shared/lib/theme.ts` and applied before first paint by a script in `index.html`. The only color is the risk scale (`--risk-high` red, `--risk-medium` yellow, `--risk-low` green, `--risk-none` blue for "no signals found", never green), used on risk badges, plus `--error` (mapped to shadcn `destructive`) for error alerts, failed status and invalid fields; everywhere else emphasis is inversion (`bg-foreground text-background`), then border weight. Fonts are self-hosted via Fontsource: Geist (UI), Geist Mono (`font-mono`, data and labels), Geist Pixel (`font-pixel`, titles). Custom utilities: `micro-label` (10px uppercase mono), `section-label` ("01 — indicators"), `halftone` (dot texture, at most one or two per view), `stagger` (entrance fade-up), `animate-status`. Use the tokens (`bg-card`, `text-muted-foreground`, `text-gray-400`), never raw hex values, in components.
- Generated `components/ui/` files are excluded from lint (`.oxlintrc.json`), because they export `cva` variants by design.

## Testing strategy

| Project | Covers | External needs |
|---|---|---|
| `Horus.ProcessApi.Tests` | Extraction, rules, `Analyzer` (risk combination, model-down fallback), prompt parsing and injection markers, Ollama provider against a stub, options validation, endpoint discovery, and full API tests on **real PostgreSQL** (Testcontainers): create returns `202 Pending` and the background worker completes it, get, search including wildcard escaping, 404, validation, health, OpenAPI | Docker |
| `Horus.BackendApi.Tests` | UI DTO mapping, validators, API tests with `FakeProcessApi` (400 before any PAPI call, 404, 503 on outage, no leaked PAPI shape), auth (401 without a token, wrong password, forged token, weak config refused), login rate limit (429), the real typed client and resilience pipeline against a stub (**POST never retried, GET retried**, query encoding), fail-fast config | none |
| Model evaluation (`EvalTests`, opt-in) | `Evals/cases.json` through the real rules and model; each case must land inside its risk bounds | a running Ollama |

No regular test needs a running model.

## Deployment shape

The Compose files set this up:

- One internal network. Only the web app and XAPI publish ports in the base file; `docker-compose.dev.yml` exposes the rest for development.
- Named volumes `horus-pgdata` and `horus-ollama`, which survive container recreation.
- .NET images are multi-stage and run as a non-root user. They install `curl` only for health checks.
- The web image bakes in `VITE_HORUS_API_BASE_URL` at build time; the build fails without it.
- Startup order: PostgreSQL healthy → PAPI healthy → XAPI → web app. Services still retry transient connections, because `depends_on` does not guarantee readiness.

## Cost estimate (indicative)

| Item | Option | Monthly |
|---|---|---|
| App VPS (web, XAPI, PAPI, Postgres) | 2 vCPU / 4 GB | ~US$6–12 |
| AI VPS (Qwen3 4B on CPU, ~3 GB RAM model) | 4–8 vCPU / 8–16 GB | ~US$20–50 |
| Backups / object storage | S3-compatible | ~US$1–5 |

## Roadmap

Done: single-operator JWT auth and rate limits at XAPI; background analysis worker; model evaluation set.

1. Per-user accounts (or an identity provider) with investigations scoped to their owner; audit log; token in an HttpOnly cookie instead of `sessionStorage`.
2. Indicator tables and correlation ("seen in N other investigations").
3. Similarity (pgvector embeddings) and campaign grouping (Cases).
4. Dashboard and threat monitoring; AI Lab beyond the evaluation set (prompt versions, false-positive tracking from analyst feedback).
