# FlowForge

FlowForge is a workflow orchestration and background job processing platform built with .NET.

The goal is to support workflows made up of dependent jobs, track their execution and later run independent jobs in parallel across background workers.

The project is being built incrementally, with reliability, messaging, observability and failure handling added only when they solve a real problem.

## Current Status

The API and Worker register the same application and data services. Each scope has its own service factory, workflow graph service, Unit of Work and EF Core context.

`WorkflowGraphService` uses Kahn's algorithm to detect circular dependencies in memory. It checks every connected part of the graph without changing the jobs or starting them. The scoped `ServiceFactory` resolves registered services from the current scope.

The workflow model includes `WorkflowDefinition`, `JobDefinition` and `JobDependency`. The `InitialCreate` migration defines the three SQL Server tables. Generic repositories share a context through the Unit of Work and support explicit transactions, application locks and stable pagination.

Background execution, RabbitMQ, retries and worker coordination remain planned.

## Tech Stack

- C#
- .NET 10
- ASP.NET Core Web API
- Entity Framework Core
- SQL Server
- .NET Worker Service
- xUnit
- SQLite for isolated repository and transaction tests
- SQL Server LocalDB for migration, constraint and application lock tests

Planned infrastructure:

- Testcontainers
- RabbitMQ
- Docker
- OpenTelemetry
- Redis where justified

## Solution Structure

```
FlowForge/
├── docs/
│   ├── architecture.md
│   ├── decisions.md
│   └── development/
│       ├── 001-project-foundation.md
│       ├── 002-workflow-model.md
│       ├── 003-database-infrastructure.md
│       ├── 004-repository-unit-of-work.md
│       ├── 005-workflow-graph-validation.md
│       └── CHANGELOG.md
│
├── src/
│   ├── FlowForge.Api
│   ├── FlowForge.Application
│   ├── FlowForge.Data
│   ├── FlowForge.Infrastructure
│   ├── FlowForge.Models
│   └── FlowForge.Worker
│
├── tests/
│   ├── FlowForge.IntegrationTests
│   └── FlowForge.UnitTests
│
├── .gitignore
├── FlowForge.slnx
├── LICENSE.txt
└── README.md
```

## Architecture

FlowForge uses a layered architecture. The graph service works directly with the supplied models. The planned request flow for services that need persistence is:

```mermaid
flowchart TD
    Controller[API controller] --> Contract[Application service interface]
    Contract --> Service[Application service]
    Service --> Persistence[Unit of Work and repositories in FlowForge.Data]
    Persistence --> Context[EF Core context]
    Context --> Database[(SQL Server)]
```

The main responsibilities are separated across projects:

- `FlowForge.Api` handles HTTP concerns.
- `FlowForge.Models` contains entities, requests, responses and shared models.
- `FlowForge.Application` contains service interfaces, implementations and registration, including the graph service and service factory.
- `FlowForge.Data` contains the EF Core context, repository and Unit of Work contracts and implementations.
- `FlowForge.Infrastructure` provides the shared Development configuration loader.
- `FlowForge.Worker` is an independent Worker Service for background job execution.

Background processing will later follow:

```
Application
    ↓
RabbitMQ
    ↓
FlowForge.Worker
    ↓
Job Handler
```

## Documentation

Project documentation is kept under `docs/`.

### Architecture

`docs/architecture.md`

Describes the current system structure, project responsibilities, application flow, workflow model and failure-handling approach.

It represents how the system is currently designed rather than a list of future ideas.

### Design Decisions

`docs/decisions.md`

Records the main technical decisions made while building FlowForge and the reason behind each one.

Current decisions include:

- Layered architecture
- SQL Server and Entity Framework Core
- Separation of Data and Infrastructure
- Identifier strategy
- Generic workflow engine
- Independent Worker Service
- Job handlers
- RabbitMQ introduction strategy
- Workflow validation
- Testing strategy
- Failure handling

### Development Notes

`docs/development/`

Contains implementation notes for individual milestones and features.

`docs/development/001-project-foundation.md`

Records the work completed while setting up the initial solution, API, Worker Service, tests, repository and documentation.

[Workflow Model](docs/development/002-workflow-model.md) describes the workflow entities and their relationships.

[Database Infrastructure](docs/development/003-database-infrastructure.md) covers the shared configuration, SQL Server mappings and tests.

[Repository and Unit of Work](docs/development/004-repository-unit-of-work.md) covers persistence, transactions, locks and pagination.

[Workflow Graph Validation](docs/development/005-workflow-graph-validation.md) explains dependency direction, cycle detection and scoped service resolution.

### Changelog

`docs/development/CHANGELOG.md`

Provides a concise history of notable changes to the project.

Detailed implementation notes remain in the milestone files, while the changelog gives a quick overview of what has been added, changed or fixed.

## Development Approach

FlowForge is developed in small milestones.

For each feature:

1. Define the problem.
2. Consider the available approaches.
3. Choose the simplest suitable design.
4. Implement the feature.
5. Add tests.
6. Verify the result.
7. Document important decisions and changes.
8. Commit the completed step.

The goal is to keep the project understandable and avoid adding infrastructure or abstractions before they are needed.

## Failure Handling

Failure handling is part of the system design rather than an afterthought.

The planned approach includes:

- `Result<T>` for expected application failures
- Global handling for unexpected exceptions
- Database transactions for related persistence operations
- Retry with backoff for transient job failures
- Permanent failure states for non-retryable jobs
- Dead-letter handling for repeatedly failing messages
- Worker recovery
- Idempotency for duplicate delivery
- Transactional outbox for database and messaging consistency

These capabilities will be introduced as the execution engine develops.

## Planned Work

### Workflow Model

- Validation of job configuration and required workflow details

### Persistence

- Integration tests with SQL Server Testcontainers

### Workflow Execution

- Workflow executions
- Job executions
- Job attempts
- Dependency resolution
- Parallel job execution
- Workflow completion tracking

### Messaging and Workers

- RabbitMQ
- Job dispatching
- Background job consumers
- Job handlers
- Multiple workers

### Reliability

- Retry policies
- Exponential backoff
- Dead-letter handling
- Idempotency
- Worker recovery
- Transactional outbox
- Cancellation

### Operations

- Structured logging
- OpenTelemetry
- Health checks
- Docker
- Docker Compose
- CI/CD

## Licence

FlowForge is licensed under the MIT License.
