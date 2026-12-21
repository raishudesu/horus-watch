# HORUS documentation

| Document | Read it to learn |
|---|---|
| [How HORUS works](how-horus-works.md) | The components, what each one owns, and what happens to a submission from browser to database |
| [Setup](setup.md) | How to run HORUS with Docker or locally, configure it, migrate the database, change the model, and troubleshoot |
| [From submission to verdict](data-flow.md) | One real submission followed step by step: the request, the stored row, the exact prompt and schema sent to the AI model, its raw reply, validation, the stored analysis and the screen DTO |
| [How analysis is made](analysis.md) | Indicator extraction, every deterministic rule, the AI step, how risk is decided, and the limits of all of it |
| [Architecture decisions](architecture/README.md) | Code conventions (vertical slices, CQRS, EndpointBase), cross-cutting design, trade-offs and roadmap |

Source specifications: [`prompts/initial-plan.md`](prompts/initial-plan.md) (product vision) and [`prompts/architecture.md`](prompts/architecture.md) (technical spec).
