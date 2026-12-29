# FlowForge

FlowForge is a workflow orchestration and background job processing platform built with .NET.

The goal is to support workflows made up of dependent jobs, track their execution and later run independent jobs in parallel across background workers.

The project is being built incrementally, with reliability, messaging, observability and failure handling added only when they solve a real problem.

## Current Status

The initial solution structure and architecture are in place.

The workflow model includes `WorkflowDefinition`, `JobDefinition` and `JobDependency`. The API and Worker share a Development configuration loader and each registers a scoped SQL Server context.

The `InitialCreate` migration has been applied to the local SQL Server database `FlowForgeDb`. The three application tables are present and there are no pending model changes. See [Database Infrastructure](docs/development/003-database-infrastructure.md) for local setup, migration commands and verification status. Workflow validation and cycle detection are still planned.

Both hosts register a scoped Unit of Work that shares one EF Core context across generic repositories. It supports explicit transactions, transaction scopes, application locks and stable pagination. The [repository and Unit of Work](docs/development/004-repository-unit-of-work.md) notes describe how saves and commits differ.

The [changelog](docs/development/CHANGELOG.md) records verification for each milestone, including the LocalDB limitation in the 29-12-2026 run.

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
│       └── CHANGELOG.md
│
├── src/
│   ├── FlowForge.Api
│   ├── FlowForge.Application
│   ├── FlowForge.Data
│   ├── FlowForge.Infrastructure
│   ├── FlowForge.Interface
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

FlowForge uses a layered architecture. The planned application flow uses thin controllers and interface-driven services.

```
Controller
    ↓
Service Interface
    ↓
Service Implementation
    ↓
Unit of Work / Repository
    ↓
FlowForge.Data
    ↓
Entity Framework Core
    ↓
SQL Server
```

The main responsibilities are separated across projects:

- `FlowForge.Api` handles HTTP concerns.
- `FlowForge.Models` contains entities, requests, responses and shared models.
- `FlowForge.Interface` contains application service contracts.
- `FlowForge.Application` contains service implementations and application logic.
- `FlowForge.Data` contains the EF Core context, repository and Unit of Work contracts and implementations.
- `FlowForge.Infrastructure` contains external infrastructure integrations.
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

- Workflow validation
- DAG cycle detection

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
