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
2. Open `.env` and set `POSTGRES_PASSWORD` to a long random value. Everything else has working defaults.
3. Build and start the stack, including the development overlay:
   ```bash
   docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
   ```
4. Wait until all five containers report `healthy`:
   ```bash
   docker compose ps
   ```
5. Open the app at http://localhost:8080.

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
| `PAPI__TimeoutSeconds` | `300` | Per-attempt timeout. Must exceed `AI__TimeoutSeconds × (AI__MaxRetries + 1)` |
| `PAPI__MaxRetries` | `1` | Retries for GET requests only. `POST /investigations` is never retried |
| `Cors__AllowedOrigins__0` | — (required) | The web app's public origin, for example `http://localhost:8080` |

### PAPI → AI

| Key | Default | Meaning |
|---|---|---|
| `AI__Provider` | `ollama` | Only `ollama` is supported today |
| `AI__BaseUrl` | — (required) | For example `http://horus-ai-api:11434` |
| `AI__Model` / `AI__ModelVersion` | `qwen3` / `4b` | Combined into the Ollama tag `qwen3:4b` |
| `AI__TimeoutSeconds` | `120` | Per-attempt inference timeout |
| `AI__MaxRetries` | `1` | Inference has no side effects, so retrying is safe |
| `AI__ApiKey` | empty | Bearer token, sent when the model host sits behind an authenticating proxy |
| `OLLAMA_VERSION` | `latest` | Ollama image tag. Pin it for reproducible production builds |
| `AI_MEMORY_LIMIT` | `8g` | Memory limit for the model container |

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

1. Set `AI__Model` and `AI__ModelVersion` in `.env` (for example `qwen3` and `1.7b` for a faster, smaller model).
2. Recreate the two services that use them:
   ```bash
   docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d horus-ai-api horus-process-api
   ```
3. Wait for the new model to download. PAPI readiness returns to `Healthy` when the configured model is present.

Old models stay in the volume. Remove one with `docker compose exec horus-ai-api ollama rm <tag>`.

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

## Production checklist

- [ ] Run `docker compose up -d --build` **without** the dev overlay.
- [ ] Set `ASPNETCORE_ENVIRONMENT=Production` and `ApiDocs__Enabled=false`.
- [ ] Set `VITE_HORUS_API_BASE_URL` and `Cors__AllowedOrigins__0` to the public HTTPS URLs.
- [ ] Put a TLS-terminating reverse proxy in front of the web app and XAPI.
- [ ] Pin `OLLAMA_VERSION`.
- [ ] If the model runs on a separate VPS, put an authenticating proxy in front of Ollama and set `AI__ApiKey`. Never expose Ollama directly.
- [ ] Schedule `pg_dump` backups.
- [ ] **Do not go public until authentication and rate limiting are built.**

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
