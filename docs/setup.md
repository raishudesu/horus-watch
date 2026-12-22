# Setup

There are two ways to run HORUS: everything in Docker (recommended), or the services directly on your machine for development.

## Requirements

| For | Need |
|---|---|
| Docker setup | Docker with Compose v2; about 10 GB of free disk (images plus the ~2.5 GB model); 8 GB of RAM for the model container |
| Local development | .NET SDK 10, Node 22+, PostgreSQL 17, and optionally Ollama |
| Running the tests | .NET SDK 10 and Docker (PAPI's database tests start a throwaway PostgreSQL through Testcontainers) |

## Option A: Docker (recommended)

These steps must run in order:

1. Create your configuration from the template:
   ```bash
   cp .env.example .env
   ```
2. Open `.env` and set these to long random values (for example `openssl rand -base64 48`). Everything else has working defaults.
   - `POSTGRES_PASSWORD`
   - `Auth__Password`: the password you sign in with, as `Auth__Username` (default `operator`)
   - `Auth__SigningKey`: at least 32 characters; changing it signs everyone out
3. Build and start the stack, including the development overlay:
   ```bash
   docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
   ```
4. Wait until all five containers report `healthy`:
   ```bash
   docker compose ps
   ```
5. Open the app at http://localhost:8080 and sign in with `Auth__Username` and `Auth__Password`.

On first start, `horus-ai-api` downloads the model (`qwen3:4b`, ~2.5 GB) into the `horus-ollama` volume. Until it finishes, investigations still work but use rules only, and PAPI's readiness reports `Degraded`. Follow the download with:

```bash
docker compose logs -f horus-ai-api
```

### What the dev overlay adds

`docker-compose.dev.yml` publishes the internal services to your machine and turns on API docs:

| URL | What |
|---|---|
| http://localhost:8080 | Web app |
| http://localhost:5080/api-docs | XAPI (BFF) API reference (Scalar) |
| http://localhost:5090/api-docs | PAPI API reference (Scalar) |
| `localhost:5432` | PostgreSQL (user and database from `.env`) |
| http://localhost:11434 | Ollama |
| http://localhost:5050 | pgAdmin, to browse the database |

**pgAdmin** opens without its own login and listens on `127.0.0.1` only, so only your machine can reach it. The **HORUS** server is already registered (`ops/pgadmin/servers.json`). On first connect it asks for `POSTGRES_PASSWORD` from `.env`; tick "Save password" to skip that next time. Investigations are in **HORUS → Databases → horus → Schemas → public → Tables → investigations**. The registered user name is `horus`: if you changed `POSTGRES_USER`, edit the server's connection settings. pgAdmin is never part of the production stack.

Without the overlay, only the web app (`WEB_PORT`) and XAPI (`XAPI_PORT`) are published.

### Stopping

```bash
docker compose -f docker-compose.yml -f docker-compose.dev.yml down       # keeps data and the model
docker compose -f docker-compose.yml -f docker-compose.dev.yml down -v    # ALSO deletes all investigations and the downloaded model
```

## Option B: Run locally without Docker

Use this to debug a service in your IDE. Each service has an `appsettings.Development.json` with localhost defaults.

1. Start PostgreSQL 17 on `localhost:5432` with user `horus`, password `horus` and database `horus`. Using Docker just for the database is fine:
   ```bash
   docker run -d --name horus-pg -p 5432:5432 -e POSTGRES_USER=horus -e POSTGRES_PASSWORD=horus -e POSTGRES_DB=horus postgres:17-alpine
   ```
2. Optional: start Ollama on `localhost:11434` and run `ollama pull qwen3:4b`. Without it, analysis runs on rules only.
3. Start PAPI. It applies migrations on startup in Development:
   ```bash
   dotnet run --project services/horus-process-api/src/Horus.ProcessApi     # http://localhost:5090
   ```
4. Start XAPI:
   ```bash
   dotnet run --project services/horus-backend-api/src/Horus.BackendApi     # http://localhost:5080
   ```
5. Start the web app. `.env.development` points it at `http://localhost:5080`:
   ```bash
   cd apps/horus-web-app && npm install && npm run dev                      # http://localhost:5173
   ```

## Configuration reference

Configuration comes from environment variables (via `.env` under Docker). A double underscore maps to a .NET configuration section: `AI__Model` is `AI:Model`. Missing or invalid required values **stop the service at startup**, with the key named in the error.

### Database (PostgreSQL and PAPI)

| Key | Default | Meaning |
|---|---|---|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | — (required) | Database credentials. Compose builds PAPI's `ConnectionStrings__PostgreSQL` from them |
| `POSTGRES_PORT` | `5432` | Host port, dev overlay only |
| `Database__MigrateOnStartup` | `false` | PAPI applies EF Core migrations at start. Fine for a single instance |

### XAPI (BFF)

| Key | Default | Meaning |
|---|---|---|
| `XAPI_PORT` | `5080` | Published host port |
| `PAPI__BaseUrl` | — (required) | How XAPI reaches PAPI, for example `http://horus-process-api:8080` |
| `PAPI__TimeoutSeconds` | `30` | Per-attempt timeout. Analysis runs in the background, so no call waits for the model |
| `PAPI__MaxRetries` | `1` | Retries for GET requests only. `POST /investigations` is never retried |
| `Cors__AllowedOrigins__0` | — (required) | The web app's public origin, for example `http://localhost:8080` |
| `XAPI_PUBLIC_URL` | `http://localhost:${XAPI_PORT}` | The URL XAPI logs at startup as the one to open in a browser |
| `Auth__Enabled` | `true` | `false` turns sign-in off: no login screen, and every endpoint is open to anyone who can reach XAPI. XAPI logs a warning at startup. Local use only |
| `Auth__Username` | — (required when enabled) | The single operator account |
| `Auth__Password` | — (required when enabled) | At least 12 characters |
| `Auth__SigningKey` | — (required when enabled) | HMAC key for the JWTs, at least 32 bytes. Rotating it signs everyone out |
| `Auth__TokenLifetimeMinutes` | `480` | How long a sign-in lasts (5–1440) |
| `RateLimits__LoginPerMinute` | `5` | Login attempts per client IP per minute |
| `RateLimits__SubmitPerMinute` | `10` | Submissions per user per minute |

### PAPI → AI

| Key | Default | Meaning |
|---|---|---|
| `AI__Provider` | `ollama` | Only `ollama` is supported today |
| `AI__BaseUrl` | — (required) | For example `http://horus-ai-api:11434` |
| `AI__Model` / `AI__ModelVersion` | `qwen3` / `4b` | Default model, the Ollama tag `qwen3:4b`. Pulled on first start; used until another model is chosen in the web app |
| `AI__TimeoutSeconds` | `120` | Per-attempt inference timeout |
| `AI__MaxRetries` | `1` | Inference has no side effects, so retrying is safe |
| `AI__ApiKey` | empty | Bearer token, sent when the model host sits behind an authenticating proxy |
| `OLLAMA_VERSION` | `latest` | Ollama image tag. Pin it for reproducible production builds |
| `AI_MEMORY_LIMIT` | `8g` | Memory limit for the model container. Passed to PAPI as `AI__MemoryLimit`, where it caps the suggested model |
| `ConnectionStrings__Redis` | — (required) | `horus-redis:6379`. Pub/sub for live investigation and download updates (PAPI and XAPI) |

### Web app

| Key | Default | Meaning |
|---|---|---|
| `VITE_HORUS_API_BASE_URL` | — (required) | XAPI's URL **as the browser sees it**. Baked in at build time; the build fails if it is missing or not an http(s) URL |
| `WEB_PORT` | `8080` | Published host port |

### Shared

| Key | Default | Meaning |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | `Development` turns on readable console logs and dev settings |
| `ApiDocs__Enabled` | `false` | Serves `/openapi/v1.json` and `/api-docs` |
| `Serilog__MinimumLevel__Default` | `Information` | Log level |

## Changing the model

Use **Model** in the web app's header. The panel shows:

- **The model host**: memory and CPU cores PAPI sees (the Docker host, or Docker Desktop's VM), capped by `AI_MEMORY_LIMIT`. GPUs are not detected, so the suggestion assumes CPU.
- **A suggestion**: the first model in the built-in list (`Features/Models/ModelCatalog.cs`, ordered by preference) whose memory and core needs fit.
- **Every model**: the built-in list plus anything else installed, with download size, memory needed and whether it fits. Download shows live progress and can be cancelled (downloading again resumes from the layers already fetched, until Ollama prunes them on restart); **Use** makes an installed model the active one (stored in the `app_settings` table, so it survives restarts); **Remove** deletes an installed model's files after a confirmation. The active model and running downloads cannot be removed.
- **Other model**: download any Ollama tag. Models outside the list are untested with HORUS and may not follow its answer format.

New analyses use the active model; one already running finishes on the old one. Run the [model evaluation](#model-evaluation) with `HORUS_EVAL_MODEL=<tag>` before relying on a new model.

`AI__Model` / `AI__ModelVersion` only set the default: the model pulled when the model store is empty, and the active model until one is chosen. A model removed in the panel is not pulled again on restart. After changing them with other models installed, download the new default in the panel: it warns while the model in use is missing, and analyses run on rules only until then.

## Database migrations

PAPI owns the schema. Migrations live in `services/horus-process-api/src/Horus.ProcessApi/Persistence/Migrations`.

```bash
dotnet tool restore

# Add a migration after changing the model (any non-empty connection string works at design time)
ConnectionStrings__PostgreSQL="Host=localhost;Database=horus" \
  dotnet ef migrations add <Name> -p services/horus-process-api/src/Horus.ProcessApi -o Persistence/Migrations

# Apply: set Database__MigrateOnStartup=true and restart PAPI, or run it explicitly
dotnet ef database update -p services/horus-process-api/src/Horus.ProcessApi
```

Back up the database before applying a migration in production:

```bash
docker compose exec horus-postgresql pg_dump -U horus horus > backup.sql
```

## Running the tests

```bash
dotnet test horus.slnx                                  # needs Docker for PAPI's database tests
cd apps/horus-web-app && npm run lint && npm run build  # build requires VITE_HORUS_API_BASE_URL
```

No test needs a running model. PAPI tests swap in `FakeInferenceProvider`, and XAPI tests swap in `FakeProcessApi`.

### Model evaluation

`Evals/cases.json` in `Horus.ProcessApi.Tests` holds labelled legitimate and scam messages with the risk each must get: a legitimate one at most `maxRisk`, a scam at least `minRisk`. The evaluation runs them through the real rules and model. It is skipped unless you point it at an Ollama:

```bash
# with the dev overlay running (Ollama on localhost:11434)
HORUS_EVAL_AI_URL=http://localhost:11434 dotnet test services/horus-process-api/tests/Horus.ProcessApi.Tests \
  --filter "FullyQualifiedName~Model_meets" --logger "console;verbosity=detailed"
```

It prints one line per case (`ok`, `FAIL`, or `KNOWN` for a documented issue) and fails if any case is out of bounds. Set `HORUS_EVAL_MODEL` (default `qwen3:4b`) to compare models. It takes about 10 seconds per case on CPU. Run it after every change to the prompt, the rules or the model, and add a case for every false positive or missed scam you find.

## Production checklist

- [ ] Run `docker compose up -d --build` **without** the dev overlay.
- [ ] Set `ASPNETCORE_ENVIRONMENT=Production` and `ApiDocs__Enabled=false`.
- [ ] Set `VITE_HORUS_API_BASE_URL` and `Cors__AllowedOrigins__0` to the public HTTPS URLs.
- [ ] Put a TLS-terminating reverse proxy in front of the web app and XAPI.
- [ ] Pin `OLLAMA_VERSION`.
- [ ] If the model runs on a separate VPS, put an authenticating proxy in front of Ollama and set `AI__ApiKey`. Never expose Ollama directly.
- [ ] Schedule `pg_dump` backups.
- [ ] Keep `Auth__Enabled=true`, and set strong, unique `Auth__Password` and `Auth__SigningKey` values.
- [ ] Behind a reverse proxy, the login rate limit sees the proxy's IP for every client. Configure forwarded headers before relying on it.
- [ ] Remember that everyone shares one account and sees every investigation. Per-user accounts are not built yet.

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| A service exits at startup with `OptionsValidationException … <Key>: …` | That configuration key is missing or invalid. Fix it in `.env` |
| `docker compose` says `set POSTGRES_PASSWORD in .env` | `.env` is missing or incomplete. Copy `.env.example` |
| The web app shows "A dependent service is unavailable" | PAPI is down or unhealthy. Check `docker compose logs horus-process-api` |
| PAPI `/health/ready` says `Degraded` | The model is unreachable or still downloading. Analysis works on rules only meanwhile |
| Every analysis says "AI assessment unavailable" | Same as above, or `AI__TimeoutSeconds` is too low for your hardware |
| The browser console shows a CORS error | `Cors__AllowedOrigins__0` does not match the web app's origin exactly (scheme, host and port) |
| The web build fails with `VITE_HORUS_API_BASE_URL must be an absolute http(s) URL` | Set it in `.env` (Docker) or `apps/horus-web-app/.env.development` (local) |
| Analysis is very slow | CPU inference of a 4B model takes about 30 s. Use a GPU host or a smaller model |
