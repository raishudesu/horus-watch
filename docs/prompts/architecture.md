# HORUS — System Architecture & Technical Design Specification

## 1. Objective

Design and establish the technical architecture for **HORUS**, an independent, AI-powered digital threat intelligence and scam investigation platform.

This task focuses on the foundational architecture, application structure, infrastructure, development conventions, and integration boundaries.

Do not immediately implement the entire business application. First establish a clean, maintainable, scalable architecture that can support future investigation features and multiple communication channels.

The architecture must prioritize:

- Separation of concerns.
- Vertical Slice Architecture.
- CQRS.
- Maintainability and extensibility.
- Containerized deployment.
- Configuration-driven infrastructure.
- Structured logging and traceability.
- Strong validation.
- Independent AI inference infrastructure.

---

# 2. System Architecture

The system consists of five primary containerized applications and services.

| Component          | Container / Project | Technology                       |
| ------------------ | ------------------- | -------------------------------- |
| Frontend           | `horus-web-app`     | Vite + React + TypeScript        |
| Backend API (XAPI) | `horus-backend-api` | .NET 10                          |
| Process API (PAPI) | `horus-process-api` | .NET 10                          |
| Database           | `horus-postgresql`  | PostgreSQL                       |
| AI API             | `horus-ai-api`      | Ollama + configurable Qwen model |

All components must be deployable through Docker and orchestrated using Docker Compose.

## 2.1 High-Level Architecture

```text
                    HORUS WEB APPLICATION
                  Vite + React + TypeScript
                            |
                            | HTTP / REST
                            v
                    BACKEND API (XAPI)
                        .NET 10
                            |
              +-------------+-------------+
              |                           |
              v                           v
       PostgreSQL                    PROCESS API
       (Docker)                        .NET 10
                                          |
                                          v
                                      HORUS AI API
                                      Ollama Runtime
                                          |
                                          v
                                      Qwen Model
```

### Backend API (XAPI)

`horus-backend-api` is the primary application-facing API.

Responsibilities:

- Expose REST endpoints to the frontend.
- Handle application requests.
- Manage authentication and authorization foundations.
- Execute application use cases.
- Perform database writes through EF Core.
- Perform database reads through Dapper.
- Coordinate processing workflows through PAPI when necessary.
- Return consistent API responses and errors.

XAPI should own the primary application data access boundary.

### Process API (PAPI)

`horus-process-api` handles processing-oriented operations.

Responsibilities:

- Execute investigation processing workflows.
- Coordinate analysis operations.
- Communicate with the AI API.
- Perform data enrichment and analysis orchestration.
- Handle potentially long-running processing operations.
- Return structured processing results to XAPI.

PAPI should have its own application boundary and should not directly depend on XAPI's internal implementation.

Keep the service boundaries explicit. Avoid unnecessary distributed transactions or direct access to another service's internal database implementation.

### AI API

`horus-ai-api` provides the AI inference infrastructure.

Technology:

- Ollama.
- Qwen model family initially.
- Dockerized deployment.

Requirements:

- Model selection must be configurable.
- Model versions must be configurable.
- Support upgrading or replacing the model without changing the application architecture.
- Model configuration must not be hardcoded.
- Expose an internal inference interface.
- Support structured input and output where possible.
- Provide health and readiness checks.
- Avoid exposing Ollama directly to public traffic.

The application should communicate with the AI API through a configurable internal URL.

Do not tightly couple PAPI to a particular Qwen model or Ollama-specific implementation. Introduce an abstraction around model inference so another inference provider can be introduced later.

---

# 3. Containerization and Infrastructure

Use Dockerfiles for application containers and Docker Compose for orchestration.

Each independently deployable application must have its own Dockerfile.

Suggested repository structure:

```text
horus/
│
├── apps/
│   └── horus-web-app/
│       ├── src/
│       ├── public/
│       ├── Dockerfile
│       └── package.json
│
├── services/
│   ├── horus-backend-api/
│   │   ├── src/
│   │   ├── tests/
│   │   └── Dockerfile
│   │
│   ├── horus-process-api/
│   │   ├── src/
│   │   ├── tests/
│   │   └── Dockerfile
│   │
│   └── horus-ai-api/
│       ├── Dockerfile
│       ├── models/
│       └── configuration/
│
├── infrastructure/
│   ├── docker/
│   ├── postgres/
│   └── scripts/
│
├── docs/
│   ├── architecture/
│   └── api/
│
├── .env.example
├── .gitignore
├── docker-compose.yml
└── README.md
```

Adjust the structure when necessary, but preserve clear boundaries between applications and infrastructure.

## 3.1 Docker Compose Requirements

Docker Compose must orchestrate:

- Frontend.
- XAPI.
- PAPI.
- PostgreSQL.
- Ollama / AI API.

Requirements:

1. Use named Docker volumes for persistent database and model data.
2. Use an internal Docker network for service-to-service communication.
3. Expose only the ports required by the intended deployment.
4. Define container health checks.
5. Configure service dependencies appropriately.
6. Use restart policies where appropriate.
7. Support separate development and production configurations.
8. Avoid embedding secrets in Dockerfiles or Compose files.
9. Support configurable resource limits where practical.
10. Ensure persistent data survives container recreation.

Do not assume that `depends_on` alone guarantees application readiness. Applications must handle dependency availability and retry transient connections where appropriate.

---

# 4. Configuration Management

Configuration must be environment-driven.

Do not hardcode:

- API URLs.
- Database connection strings.
- Service endpoints.
- Model names.
- Model versions.
- Ports.
- Credentials.
- External provider endpoints.
- Timeouts.
- Retry policies.

Use environment variables and the .NET Options Pattern.

## 4.1 Environment Configuration

Provide:

- `.env.example` containing documented configuration keys and safe example values.
- Local development configuration.
- Production configuration guidance.
- Docker Compose environment mappings.

Suggested configuration:

```env
# Frontend
VITE_HORUS_API_BASE_URL=

# XAPI
ASPNETCORE_ENVIRONMENT=
ASPNETCORE_URLS=
ConnectionStrings__PostgreSQL=

# PAPI
PAPI__BaseUrl=
PAPI__TimeoutSeconds=

# AI
AI__BaseUrl=
AI__Provider=
AI__Model=
AI__ModelVersion=
AI__TimeoutSeconds=

# Logging
Serilog__MinimumLevel__Default=

# PostgreSQL
POSTGRES_DB=
POSTGRES_USER=
POSTGRES_PASSWORD=
POSTGRES_PORT=
```

Expand this configuration as necessary.

## 4.2 Configuration Validation

Use the Options Pattern with:

- `IOptions<T>` or `IOptionsMonitor<T>` where appropriate.
- FluentValidation for options validation.
- `ValidateOnStart()` to validate configuration during application startup.

Requirements:

- Missing required configuration must cause startup failure.
- Invalid URLs must cause startup failure.
- Invalid ports, timeouts, and model configuration must be rejected.
- Error messages should clearly identify the invalid configuration key.
- Never silently substitute production-critical configuration with localhost or arbitrary defaults.

For the frontend, implement startup configuration validation. Since Vite exposes `VITE_` variables at build time, ensure required frontend URLs are validated during the build or through an explicit runtime configuration mechanism.

The build must fail when required build-time configuration is missing.

For runtime-configurable frontend deployments, use a generated runtime configuration file rather than assuming Vite environment variables can change after the application has been built.

---

# 5. Backend Technology Standards

Both XAPI and PAPI must use .NET 10.

Use the following libraries:

| Library                                        | Purpose                           |
| ---------------------------------------------- | --------------------------------- |
| MediatR                                        | Command and query dispatching     |
| FluentValidation                               | Request and command validation    |
| FluentValidation.DependencyInjectionExtensions | Validator registration            |
| Dapper                                         | Database reads                    |
| EF Core                                        | Database writes                   |
| Serilog                                        | Structured logging                |
| Scalar                                         | API documentation and exploration |
| Npgsql                                         | PostgreSQL connectivity           |

Use compatible, maintained package versions.

## 5.1 MediatR and CQRS

Implement CQRS using MediatR.

Separate operations into:

- Commands: Operations that change application state.
- Queries: Operations that retrieve application data.

Use request and response contracts appropriate to each use case.

Avoid placing application logic in controllers or endpoints.

Handlers should contain the use-case-specific orchestration and business rules.

## 5.2 FluentValidation

Use FluentValidation for command, query, and request validation.

Requirements:

- Register validators through dependency injection.
- Use a MediatR pipeline behavior to execute validators before handlers.
- Support multiple validators for a request.
- Return consistent validation errors.
- Do not duplicate validation logic unnecessarily between endpoint and handler layers.

Configuration validation should also use FluentValidation through the Options Pattern.

## 5.3 Dapper for Reads

Use Dapper for database read operations.

Requirements:

- Use parameterized queries.
- Avoid SQL injection.
- Keep SQL queries close to their respective vertical slices.
- Use appropriate connection management.
- Support asynchronous database operations.
- Avoid unnecessary generic repository abstractions.

Read queries should return dedicated response models or DTOs.

## 5.4 EF Core for Writes

Use EF Core for database write operations.

Requirements:

- Use migrations.
- Maintain a consistent DbContext.
- Use asynchronous operations.
- Apply transactions when multiple writes must succeed together.
- Support cancellation tokens.
- Keep entity persistence concerns separate from endpoint implementation.

Do not introduce a generic repository layer merely to wrap EF Core.

## 5.5 Serilog and Traceability

Use Serilog for structured logging.

Requirements:

- Configure console logging.
- Support JSON structured logging where appropriate.
- Include correlation and trace identifiers.
- Include request method, path, status code, and execution duration.
- Include exception details.
- Avoid logging credentials, tokens, sensitive messages, and unnecessary personal information.

Use distributed tracing conventions.

Propagate W3C `traceparent` and `tracestate` headers between XAPI, PAPI, and AI API calls where supported.

Use `Activity.Current.TraceId` as the primary trace identifier and include it in structured logs.

Support a correlation ID for application-level request tracking when necessary.

---

# 6. Architectural Style and Patterns

Use **Vertical Slice Architecture** as the primary application organization strategy.

Combine it with CQRS and MediatR.

## 6.1 Vertical Slice Architecture

Each use case must be self-contained in its own feature folder.

A vertical slice should contain the components required to execute that particular use case:

- Command or Query.
- Handler.
- Endpoint.
- Request and Response.
- Validator.
- Errors or feature-specific error definitions.

Example:

```text
Features/
│
├── Investigations/
│   ├── CreateInvestigation/
│   │   ├── Command.cs
│   │   ├── Handler.cs
│   │   ├── Endpoint.cs
│   │   ├── Request.cs
│   │   ├── Response.cs
│   │   ├── Validator.cs
│   │   └── Errors.cs
│   │
│   ├── GetInvestigation/
│   │   ├── Query.cs
│   │   ├── Handler.cs
│   │   ├── Endpoint.cs
│   │   ├── Response.cs
│   │   └── Errors.cs
│   │
│   └── SearchInvestigations/
│       ├── Query.cs
│       ├── Handler.cs
│       ├── Endpoint.cs
│       ├── Response.cs
│       └── Validator.cs
```

Rules:

- Organize by business capability and use case, not technical layer.
- Keep feature-specific implementation inside the feature.
- Avoid a shared service layer spanning unrelated features.
- Avoid unnecessary abstractions.
- Avoid generic repositories and generic CRUD service layers.
- Shared infrastructure is allowed when genuinely cross-cutting.
- Reuse should be intentional, not forced.

## 6.2 CQRS + MediatR

A typical request flow:

```text
HTTP Request
     |
     v
Endpoint
     |
     v
MediatR
     |
     v
Validation Pipeline
     |
     v
Command / Query Handler
     |
     +------> EF Core (Writes)
     |
     +------> Dapper (Reads)
     |
     v
Response
```

Use pipeline behaviors for cross-cutting concerns such as validation and appropriate request logging.

Avoid placing business logic in pipeline behaviors.

---

# 7. Endpoint Architecture

Implement a reusable endpoint base class using the Template Method pattern and reflection-based endpoint discovery.

Suggested locations:

```text
Common/
├── Abstractions/
│   └── Endpoints/
│       └── EndpointBase.cs
│
└── Extensions/
    └── EndpointRegistrationExtensions.cs
```

## 7.1 EndpointBase

Create a reusable `EndpointBase` abstraction for defining HTTP endpoints.

The base class should encapsulate common endpoint mapping behavior while allowing individual feature endpoints to define their own HTTP method, route, authorization requirements, and request handling.

Use the Template Method pattern to establish a consistent endpoint registration lifecycle.

The base class should not become a business logic abstraction.

## 7.2 Reflection-Based Discovery

Implement an endpoint registration extension that:

- Scans the application assembly for endpoint implementations.
- Registers and maps discovered endpoints automatically.
- Avoids manually registering each endpoint in Program.cs.
- Supports endpoint grouping and API versioning when appropriate.
- Produces predictable and deterministic endpoint registration.

Use an explicit endpoint contract or interface to identify discoverable endpoint classes.

Avoid discovering arbitrary classes through reflection.

Ensure endpoint registration is compatible with Scalar and OpenAPI documentation.

Provide a working example of at least one command endpoint and one query endpoint.

---

# 8. API Documentation with Scalar

Both XAPI and PAPI must expose API documentation using Scalar.

Requirements:

- Integrate ASP.NET Core OpenAPI generation.
- Configure Scalar UI.
- Provide clear endpoint summaries and descriptions.
- Document request and response schemas.
- Document validation failures and other relevant error responses.
- Support cancellation and appropriate HTTP status codes.
- Keep documentation available in development.
- Make production exposure configurable.

Suggested paths:

```text
/api-docs
/openapi/v1.json
```

Do not hardcode documentation URLs inside application logic.

Ensure reflection-discovered endpoints are included in generated OpenAPI documents.

---

# 9. Service Communication

Use HTTP APIs initially for communication between XAPI, PAPI, and AI API.

Requirements:

- Use typed HttpClient instances.
- Use configurable base URLs.
- Configure timeouts.
- Propagate trace context.
- Handle transient network failures.
- Use cancellation tokens.
- Implement appropriate retry and timeout policies.
- Avoid retrying non-idempotent operations blindly.

PAPI should own AI orchestration and model-specific communication.

XAPI should not need to understand Ollama-specific request formats.

Keep AI provider-specific implementations behind an abstraction.

For long-running investigations, design the architecture so asynchronous processing and job status tracking can be introduced without redesigning the entire platform.

---

# 10. Health Checks and Observability

Implement health checks for each .NET API.

Include:

- Liveness checks.
- Readiness checks.
- PostgreSQL connectivity.
- PAPI dependency availability where relevant.
- AI API availability where relevant.

Expose consistent health endpoints, such as:

```text
/health/live
/health/ready
```

Docker Compose should use appropriate health checks.

Do not make an API unhealthy merely because an optional external intelligence provider is unavailable.

Distinguish between critical and optional dependencies.

---

# 11. Database and Migration Strategy

Use PostgreSQL hosted through Docker Compose.

Requirements:

- Persistent database volume.
- Configurable credentials and port.
- EF Core migrations.
- Clear migration ownership.
- Separate application data concerns from infrastructure configuration.

XAPI should own the initial application database schema and write operations.

PAPI should not independently modify XAPI-owned tables.

Use Dapper for reading data from the appropriate database boundary.

Avoid coupling PAPI directly to XAPI's EF Core DbContext or entity classes.

For future database ownership separation, use explicit APIs or messaging contracts rather than sharing internal persistence models.

---

# 12. Development and Deployment Standards

Provide:

- Dockerfiles for all applications.
- Docker Compose configuration.
- `.env.example`.
- Development instructions.
- Production deployment instructions.
- Database migration instructions.
- AI model download and configuration instructions.
- API documentation instructions.

Use multi-stage Docker builds where appropriate.

Ensure the frontend and .NET applications can be built independently.

The AI model should use a persistent volume so model downloads do not need to be repeated after container recreation.

Do not include model weights in the application image unless there is a specific deployment requirement.

---

# 13. Testing Standards

Establish a testing foundation for both .NET APIs.

Include:

- Unit tests for handlers.
- Validator tests.
- Endpoint integration tests.
- Database integration tests where appropriate.
- Configuration validation tests.
- Endpoint discovery tests.
- Service communication tests.

Use appropriate test doubles for external dependencies.

Do not make unit tests dependent on a running Ollama instance.

Provide a way to substitute a mock AI inference provider during tests.

---

# 14. Architecture Deliverables

Before implementing business features, produce the following:

1. System architecture diagram.
2. Repository and solution structure.
3. Docker Compose design.
4. Environment configuration specification.
5. XAPI architecture.
6. PAPI architecture.
7. AI API integration design.
8. Database connectivity and migration strategy.
9. EndpointBase and reflection discovery implementation.
10. MediatR and FluentValidation pipeline design.
11. Dapper and EF Core usage conventions.
12. Serilog and distributed tracing configuration.
13. Scalar documentation configuration.
14. Health check strategy.
15. Testing strategy.
16. Local development and deployment guide.

Include architecture decisions and explain important trade-offs.

---

# 15. Implementation Constraints

Follow these constraints strictly:

- Use .NET 10.
- Use Vite, React, and TypeScript for the frontend.
- Use Docker and Docker Compose.
- Use PostgreSQL.
- Use Ollama with a configurable Qwen model initially.
- Use MediatR and FluentValidation.
- Use Dapper for reads.
- Use EF Core for writes.
- Use Serilog for structured logging.
- Use Scalar for API documentation.
- Follow Vertical Slice Architecture and CQRS.
- Use Options Pattern with FluentValidation and ValidateOnStart.
- Use EndpointBase with Template Method and reflection-based discovery.
- Never hardcode service URLs or required environment-specific values.
- Fail fast when required configuration is missing or invalid.
- Avoid unnecessary abstraction and premature complexity.
- Keep feature implementations independent.
- Do not introduce a shared business service layer spanning features.
- Do not tightly couple application logic to a specific AI model.

**Final instruction:** Establish the architecture first. Do not generate all business features or invent unnecessary domain functionality. Implement only the infrastructure and representative vertical slices necessary to validate the architecture. Keep the solution buildable and runnable at every milestone.
