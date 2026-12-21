# HORUS — The Watchful Guardian

*See through deception. Protect what matters.*

An AI-assisted scam investigation workstation for the Philippines. Submit a suspicious SMS, email or link. HORUS extracts indicators, applies deterministic rules, asks a self-hosted small model for a hypothesis, and stores the investigation with every finding traceable to its evidence.

## Quick start

```bash
cp .env.example .env          # then set POSTGRES_PASSWORD
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
```

Open http://localhost:8080. The first start downloads the model (~2.5 GB); until it finishes, analysis uses rules only.

## Documentation

- [How HORUS works](docs/how-horus-works.md): components and the life of a submission
- [Setup](docs/setup.md): Docker, local development, configuration, migrations, troubleshooting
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

**Authentication is not implemented yet. Do not expose XAPI to the public internet.**
