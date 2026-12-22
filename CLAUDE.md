# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

HORUS is an AI-assisted scam investigation workstation for the Philippines: submit a suspicious SMS, email or link; it extracts indicators, applies deterministic rules, asks a self-hosted small model (Ollama, `qwen3:4b`) for a hypothesis, and stores everything traceable to its evidence. Deeper docs live in `docs/` (`how-horus-works.md`, `data-flow.md`, `analysis.md`, `setup.md`, `architecture/README.md`); the original specs are in `docs/prompts/`.

## Commands

The .NET 10 SDK may be installed user-local. If `dotnet` is not on PATH, prefix shell sessions with:
`export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH" DOTNET_NOLOGO=1`

```bash
# Full stack (web :8080, XAPI :5080, PAPI :5090, Postgres :5432, Redis :6379, Ollama :11434, pgAdmin :5050)
cp .env.example .env   # set POSTGRES_PASSWORD, Auth__Password, Auth__SigningKey
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build horus-process-api   # rebuild one service

# .NET (from repo root)
dotnet build horus.slnx
dotnet test horus.slnx                         # PAPI API tests need Docker (Testcontainers Postgres)
dotnet test services/horus-backend-api/tests/Horus.BackendApi.Tests --filter "FullyQualifiedName~AuthTests"
dotnet test services/horus-process-api/tests/Horus.ProcessApi.Tests --filter "FullyQualifiedName~RiskRulesTests.Flags_known_signals"

# Model evaluation (opt-in; skipped unless HORUS_EVAL_AI_URL is set; ~10 s per case on CPU)
HORUS_EVAL_AI_URL=http://localhost:11434 dotnet test services/horus-process-api/tests/Horus.ProcessApi.Tests \
  --filter "FullyQualifiedName~Model_meets" --logger "console;verbosity=detailed"

# EF Core migrations (PAPI owns the schema)
dotnet tool restore
# any non-empty connection string works at design time
ConnectionStrings__PostgreSQL="Host=localhost;Database=horus" \
  dotnet ef migrations add <Name> -p services/horus-process-api/src/Horus.ProcessApi -o Persistence/Migrations

# Web app (apps/horus-web-app)
npm run dev
npm run lint                                    # oxlint; src/components/ui/** is ignored
VITE_HORUS_API_BASE_URL=http://localhost:5080 npm run build   # build fails without this env var
npx shadcn@latest add <component>               # then: sed -i 's|from "cn"|from "@/lib/utils"|' src/components/ui/*.tsx
```

Run .NET services locally with `dotnet run --project services/<svc>/src/<Project>`; their `appsettings.Development.json` point at `localhost` Postgres/Ollama/PAPI and include dev-only auth credentials.

## Architecture

Request path: **web app → XAPI → PAPI → PostgreSQL / Ollama**. Only the web app and XAPI are published in production compose.

- **XAPI** (`services/horus-backend-api`, `Horus.BackendApi`) is a thin Backend-for-Frontend. It **owns no database**. It authenticates (JWT, `Security/SecurityRegistration.cs`), rate-limits, validates, forwards to PAPI through the typed `IProcessApiClient` (`ProcessApi/`), and reshapes PAPI responses into UI DTOs (e.g. `GetInvestigation/Handler.ToView` flattens `analysis` into `indicators` / `ruleFindings` / `aiAssessment`). POST to PAPI is never retried (`retryUnsafeMethods: false`); GETs are.
- **PAPI** (`services/horus-process-api`, `Horus.ProcessApi`) is the business layer and sole owner of PostgreSQL and the model. EF Core for writes, Dapper with hand-written SQL for reads. Has no auth; it must stay on the internal network.
- **Analysis is asynchronous.** `POST /investigations` saves the row as `Pending` and returns `202`. `AnalysisWorker` (a `BackgroundService`) claims the oldest Pending row with `FOR UPDATE SKIP LOCKED`, holding the lock for the whole analysis, then runs `Analyzer`: `IndicatorExtractor` → `RiskRules` → `IInferenceProvider` (Ollama). Overall risk = max(rule severities, model risk); if the model fails the result is rule-only, never an error. After commit the worker publishes `{id,status}` to Redis through `IEventPublisher` (`RedisRegistration.InvestigationSettledChannel`, pub/sub only); XAPI streams it as server-sent events at `GET /api/v1/investigations/events` (`SubscribeInvestigations`), and the web app (one fetch-based stream per tab, so the JWT stays in a header) re-reads history and the open detail on each event and on every reconnect. Lost events only delay the UI; there is no polling.
- **Model management** (`Features/Models/` in PAPI and XAPI, `features/models/` in web): the active model is the `ai.model` row in `app_settings` (falls back to `AI:Model`/`AI:ModelVersion`) and is read per analysis by `IActiveModel`. `ModelCatalog` holds the curated list (preference order) and `Suggest` (first that fits memory + cores; memory = PAPI's `GC` view capped by `AI:MemoryLimit`). `ModelDownloads` (in-memory, one pull per tag, cancellable via `DELETE /models/downloads?tag=`) streams Ollama `/api/pull` via `IModelRuntime` and publishes progress on `RedisRegistration.ModelDownloadChannel`; XAPI streams it at `GET /api/v1/models/downloads/events`. The active model and running downloads cannot be deleted (409). Every SSE stream sends a `ready` event once its Redis subscription is active (`IEventStream` yields a null first, `ServerSentEvents.Stream` names it), so clients can re-read then without missing events; if Redis is down the request is a 503 instead, and if Redis drops mid-stream the stream ends so the client reconnects and re-reads.
- **The model only sees channel + raw content** (not indicators or rule findings). `Inference/AssessmentPrompt.cs` holds the system prompt, the JSON schema passed as Ollama `format` (field order matters: `summary`, `tactics` before the verdict), injection markers, and `Parse`, which re-validates every reply. `docs/data-flow.md` quotes the prompt verbatim, so update it when the prompt changes.
- The stored `analysis` is a versioned jsonb document (`Analysis.cs`, contract `1.0`); `risk_level` is also a column for listing/filtering.
- Enums (`Channel`, `InvestigationStatus`, `RiskLevel`) are duplicated per service (PAPI `Contracts.cs`, XAPI `Features/Investigations/Enums.cs`, web `features/investigations/model.ts`) and travel as strings; change all three together.

### Shared conventions (both .NET services, `services/shared/Horus.BuildingBlocks`)

- **Vertical slices + CQRS with MediatR**: each use case is a folder `Features/<Area>/<UseCase>/` with `Command`/`Query`, `Validator`, `Handler`, `Response`, `Endpoint`.
- **Endpoints derive from `EndpointBase`** (Template Method) and are discovered by reflection and mapped under `/api/v1`; the operation name defaults to the folder name. Adding an endpoint changes the endpoint count asserted in each service's `Endpoint_discovery_is_deterministic` / `Discovery_is_deterministic` test.
- FluentValidation runs in a MediatR pipeline behavior → `400` ProblemDetails. `GlobalExceptionHandler` maps downstream `HttpRequestException`/Polly rejections → `503`; every problem carries `traceId`.
- Options are bound with `AddValidatedOptions<T, TValidator>(section)` and validated on start: bad config fails startup with a message naming the key (e.g. `PAPI:BaseUrl`).
- `AddHorusDefaults` / `UseHorusDefaults` / `MapHorusEndpoints` wire Serilog, ProblemDetails, health (`/health/live`, `/health/ready` with checks tagged `ready`), OpenAPI + Scalar at `/api-docs` when `ApiDocs:Enabled`, and the startup "is up at <url>" log (`Hosting:PublicUrl`).
- Build settings: central package versions in `Directory.Packages.props` with **transitive pinning** (used to pin security fixes), `TreatWarningsAsErrors` in `Directory.Build.props` — a vulnerable transitive package (NU1903) breaks the build. MediatR is pinned to 12.5.0 (last Apache-2.0 release); do not upgrade.

### Web app (`apps/horus-web-app`)

Vite + React 19 + TypeScript + Tailwind v4 + shadcn/ui (new-york). Minimal monochrome design system in `src/index.css`: gray ramp re-mapped by `.dark` (light/dark/system, `shared/lib/theme.ts`), color only on risk badges (`risk-*`) and errors (`destructive`), Geist/Geist Mono/Geist Pixel self-hosted, utilities `micro-label`, `section-label`, `halftone`, `stagger`; use tokens, not hex. Design rules: `.claude/skills/horus-minimal-design/SKILL.md`. Organised as **one slice per use case** under `src/features/<area>/<use-case>/` (`api.ts` mirroring exactly one XAPI endpoint + its component). Slices never import each other; `src/app/App.tsx` composes them and owns cross-slice state. `src/shared/api/http.ts` is the only place that knows the base URL, error format and auth header; `src/shared/api/auth.ts` holds the token (sessionStorage). Component files must export only components (oxlint `only-export-components`). Use the `@/` alias.

### Configuration and auth

- Config comes from `.env` (gitignored, holds secrets) via Compose; `__` maps to .NET sections (`AI__Model` → `AI:Model`).
- `Auth__Enabled=false` turns sign-in off (all endpoints open, web skips the login screen via `GET /api/v1/auth/status`); credentials are only validated when enabled.
- `docker-compose.dev.yml` exposes internal services, enables API docs and auto-migration, and adds pgAdmin (127.0.0.1 only, server pre-registered from `ops/pgadmin/servers.json`).

## Testing notes

- No regular test needs a running model or Redis: PAPI tests use `FakeInferenceProvider`, `FakeModelRuntime` and `FakeEventPublisher` (`Fakes.cs`), XAPI tests use `FakeProcessApi` and `FakeEventStream`. XAPI test clients log in via `XapiFactory.AuthorizedClientAsync()`.
- Analysis is async, so PAPI API tests poll with `PollUntilSettled` instead of asserting right after POST.
- `Evals/cases.json` (in `Horus.ProcessApi.Tests`) is the labelled evaluation set: legit cases need `maxRisk`, scams `minRisk`, `knownIssue` reports without failing. Add a case for every false positive or missed scam, and run the eval after changing the prompt, rules or model.

## Repo conventions

- Files used inside Linux containers (`*.sh`, `Dockerfile`, `*.conf`) must keep LF line endings (`.gitattributes`).
- Commits follow Conventional Commits, split by feature (`feat(papi)`, `feat(xapi)`, `feat(web)`, `build`, `docs`, `test(papi)`).
