<img src="apps/horus-web-app/public/favicon.svg" alt="HORUS logo" width="96" height="96">

# HORUS — The Watchful Guardian

*See through deception. Protect what matters.*

An AI-assisted scam investigation workstation for the Philippines. Submit a suspicious SMS, email or link. HORUS extracts indicators, applies deterministic rules, asks a self-hosted small model for a hypothesis, and stores the investigation with every finding traceable to its evidence.

## Quick start

```bash
cp .env.example .env          # then set POSTGRES_PASSWORD, Auth__Password, Auth__SigningKey
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
```

Open http://localhost:8080 and sign in with `Auth__Username` / `Auth__Password`. The first start downloads the model (~2.5 GB); until it finishes, analysis uses rules only.

## Documentation

- [How HORUS works](docs/how-horus-works.md): components and the life of a submission
- [Setup](docs/setup.md): Docker, local development, configuration, migrations, troubleshooting
- [From submission to verdict](docs/data-flow.md): one real submission traced through every step, including what the AI receives and returns
- [How analysis is made](docs/analysis.md): extraction, rules, the AI step, risk scoring
- [Architecture decisions](docs/architecture/README.md): conventions, trade-offs, roadmap

## Layout

```text
apps/horus-web-app/          Vite + React + TypeScript + Tailwind + shadcn/ui workspace UI, one slice per use case
services/horus-backend-api/  XAPI (.NET 10): Backend-for-Frontend; validates, forwards to PAPI, shapes UI DTOs; owns no data
services/horus-process-api/  PAPI (.NET 10): business layer; investigations, analysis pipeline, PostgreSQL, model abstraction
services/horus-ai-api/       Ollama image + model bootstrap
services/shared/             Horus.BuildingBlocks: EndpointBase, discovery, validation, logging, resilience
docker-compose.yml           Production-shaped stack
docker-compose.dev.yml       Dev overlay (host ports, API docs, auto-migrate)
```

**Sign-in is a single operator account (`Auth__Username` / `Auth__Password` in `.env`); everyone who signs in sees every investigation.** See [the security model](docs/how-horus-works.md#security-model-as-it-stands) before exposing HORUS publicly.
