# FlowForge Architecture

## Overview

FlowForge is a workflow orchestration and background job processing platform.

A workflow represents a process or objective accomplished through a collection of jobs. Dependencies determine the order in which jobs execute, while independent jobs can run in parallel.

FlowForge separates the API from the Worker Service. Hangfire stores queued tasks in SQL Server so the Worker can process them independently.

## Solution Structure

```text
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
│       ├── 006-api-responses-and-exception-handling.md
│       ├── 007-background-tasks.md
│       └── CHANGELOG.md
├── src/
│   ├── FlowForge.Api
│   ├── FlowForge.Application
│   ├── FlowForge.Data
│   ├── FlowForge.Infrastructure
│   │   └── BackgroundTasks/
│   ├── FlowForge.Models
│   └── FlowForge.Worker
├── tests/
│   ├── FlowForge.IntegrationTests
│   └── FlowForge.UnitTests
├── .gitignore
├── FlowForge.slnx
├── LICENSE.txt
└── README.md
```

## Projects

### FlowForge.Api

The ASP.NET Core Web API provides the HTTP entry point to FlowForge.

Its responsibilities include:

- Controllers
- Middleware
- OpenAPI and Swagger
- Dependency registration
- Authentication and authorisation

Controllers map service results to HTTP responses. The API handles exceptions, empty error responses and request validation separately.

### FlowForge.Models

Contains entities, entity configurations and shared application models.

- Entities
- Configurations
- DTOs
- Enums
- Common models

Requests and responses are organised under `Dtos/Requests` and `Dtos/Responses`.

Entity configurations define database mappings, property constraints, indexes and relationships using the EF Core Fluent API.

FlowForge.Models has no dependencies on other FlowForge projects.

### FlowForge.Application

The `Interfaces` and `Services` folders contain application service contracts and implementations. `AddFlowForgeApplication()` registers `IServiceFactory` and `IWorkflowGraphService` as scoped services in both hosts.

`ServiceFactory` resolves services through the current scope's `IServiceProvider`. Each service receives its own repositories and other direct dependencies through its constructor and keeps them in private readonly fields.

`WorkflowGraphService` uses Kahn's algorithm to detect circular dependencies in memory. It needs no repository, service factory or database connection.

### FlowForge.Data

Handles database access and persistence using Entity Framework Core and SQL Server.

Its responsibilities include:

- Database context
- Database connection management
- Database migrations

The repository and Unit of Work interfaces and implementations live in `FlowForge.Data`. Each scoped Unit of Work caches a repository per entity type. The repositories share the same context and participate in its transactions. Pagination models live in `FlowForge.Models`.

Entity configurations are maintained in FlowForge.Models and applied through the database context.

### FlowForge.Infrastructure

Infrastructure provides the shared Development configuration loader, the API logger and the background task contracts, queue and Hangfire registration.

The queue submits a typed request and returns a job ID. The API calls `AddBackgroundTaskClient` and exposes `/hangfire` only in Development. The Worker calls `AddBackgroundTasks` to register the client and start the server.

Planned integrations include:

- RabbitMQ
- Redis
- OpenTelemetry
- External APIs
- File and storage services

Infrastructure uses Data’s `BuildConnectionString` method for Hangfire. Data does not depend on Infrastructure.

### FlowForge.Worker

The Worker resolves each task handler in a scope. A task can run after the API stops.

### FlowForge.UnitTests

Contains isolated tests for workflow graphs, connection strings, pagination, repository validation, service results, HTTP mapping and queue behaviour.

### FlowForge.IntegrationTests

Covers service resolution, scoped registration, database operations, model metadata and configuration. In-memory HTTP tests cover middleware, controller responses and validation. Background task tests cover client and server registration, retry settings and queue processing.

Repository and transaction tests use in-memory SQLite. The migration, constraint and Hangfire tests use isolated SQL Server LocalDB databases. The lock test uses a unique resource in LocalDB. Configuration, dependency injection and model tests do not require a live connection.

## Application Flow

Graph validation runs entirely in memory. The planned request flow for services with persistence needs is separate.

```mermaid
flowchart TD
    Caller[Application caller] --> Graph[IWorkflowGraphService]
    Graph --> Check[WorkflowGraphService]
    Check --> Result[Cycle present or absent]
    Controller[API controller] --> Contract[Application service interface]
    Contract --> Service[Application service]
    Service --> Data[Unit of Work and repositories]
    Data --> Context[EF Core context]
    Context --> Database[(SQL Server)]
```

Background tasks use a separate execution flow.

```mermaid
flowchart LR
    A[API client] --> B[Infrastructure: BackgroundTaskQueue]
    B --> C[(SQL Server)]
    C --> D[FlowForge.Worker]
    D --> E[Task handler]
```

The Worker can process a queued request after the API stops. The queue does not track workflow dependencies.

## Workflow Model

The workflow model consists of three entities.

| Entity | Responsibility |
| --- | --- |
| WorkflowDefinition | Represents a workflow |
| JobDefinition | Represents a task within a workflow |
| JobDependency | Represents a prerequisite relationship between jobs |

Each job belongs to a workflow and has a unique key within that workflow.

A job can have multiple prerequisites and can also serve as a prerequisite for other jobs.

### Entity Relationship Diagram

```mermaid
erDiagram
    WorkflowDefinition ||--o{ JobDefinition : contains
    JobDefinition ||--o{ JobDependency : dependent
    JobDefinition ||--o{ JobDependency : prerequisite

    WorkflowDefinition {
        string Id PK
        string Name
        string Description
        bool Active
        datetimeoffset CreatedAt
        datetimeoffset UpdatedAt
    }

    JobDefinition {
        string Id PK
        string WorkflowDefinitionId FK
        string Key
        string Name
        string Description
        string JobType
        string Configuration
        datetimeoffset CreatedAt
        datetimeoffset UpdatedAt
    }

    JobDependency {
        long Id PK
        string WorkflowDefinitionId FK "Part of both composite foreign keys"
        string JobDefinitionId FK
        string DependsOnJobDefinitionId FK
    }
```

### Class Diagram

```mermaid
classDiagram
    class WorkflowDefinition {
        +string Id
        +string Name
        +string? Description
        +bool Active
        +DateTimeOffset CreatedAt
        +DateTimeOffset? UpdatedAt
        +ICollection~JobDefinition~ JobDefinitions
    }

    class JobDefinition {
        +string Id
        +string WorkflowDefinitionId
        +string Key
        +string Name
        +string? Description
        +string JobType
        +string? Configuration
        +DateTimeOffset CreatedAt
        +DateTimeOffset? UpdatedAt
        +WorkflowDefinition WorkflowDefinition
        +ICollection~JobDependency~ Dependencies
        +ICollection~JobDependency~ Dependents
    }

    class JobDependency {
        +long Id
        +string WorkflowDefinitionId
        +string JobDefinitionId
        +string DependsOnJobDefinitionId
        +JobDefinition JobDefinition
        +JobDefinition DependsOnJobDefinition
    }

    WorkflowDefinition "1" --> "0..*" JobDefinition : JobDefinitions
    JobDefinition "1" --> "0..*" JobDependency : Dependencies
    JobDefinition "1" --> "0..*" JobDependency : Dependents
```

### Workflow Flow Diagram

The following example illustrates the intended execution of a document processing workflow.

```mermaid
flowchart TD
    A[Validate Document] --> B[Extract Content]

    B --> C[Classify Document]
    B --> D[Generate Summary]
    B --> E[Extract Metadata]

    C --> F[Index Document]
    D --> F
    E --> F

    F --> G[Send Notification]
```

Classification, summarisation and metadata extraction can run independently after content extraction.

Indexing depends on all three jobs, while notification depends on successful indexing.

Workflow definitions describe what is executed. Future execution records will track individual workflow runs, job states, attempts and failures.

Further details are available in the [Workflow Model](development/002-workflow-model.md).

## Database Persistence

FlowForge uses SQL Server with Entity Framework Core.

Every table has its own primary key named `Id`. Major entities use string GUIDs, while smaller internal records and relationship entities use numeric identifiers.

The workflow entity configurations define:

- Primary keys
- Foreign keys
- Property constraints
- Unique indexes
- Restricted deletion
- Self-dependency prevention
- Composite foreign keys that keep dependencies within one workflow

Database connections, context registration, migrations and persistence operations belong to FlowForge.Data.

Both hosts load local Development settings through FlowForge.Infrastructure and call `AddFlowForgeData()`. The scoped context reads the effective configuration when it is resolved. Neither host applies EF Core migrations on startup. Hangfire prepares its own schema in the same database.

The [database infrastructure](development/003-database-infrastructure.md) milestone describes the connection settings, constraints and initial migration. The initial migration defines the three workflow tables.

## Failure Handling

FlowForge distinguishes between application, database and background execution failures.

The API returns Problem Details for mapped failures. The [response and exception handling notes](development/006-api-responses-and-exception-handling.md) describe the HTTP mappings. Hangfire retries failed tasks three times by default, then marks them as failed.

| Failure | Handling |
| --- | --- |
| Expected application failure | `Result<T>` mapped to HTTP |
| Unexpected exception | Global exception handling and logging |
| Database operation failure | Transaction rollback |
| Task exception | Retry after 10, 30 and 60 seconds by default |
| Retries exhausted | Hangfire records a failed job |

Workflow dependency checks and cancellation are separate from Hangfire retries.

## Project Dependencies

FlowForge follows a one-way project dependency structure.

```mermaid
flowchart TD
    API[FlowForge.Api]
    Worker[FlowForge.Worker]
    Application[FlowForge.Application]
    Data[FlowForge.Data]
    Infrastructure[FlowForge.Infrastructure]
    Models[FlowForge.Models]

    API --> Application
    API --> Data
    API --> Infrastructure
    API --> Models

    Worker --> Application
    Worker --> Data
    Worker --> Infrastructure
    Worker --> Models

    Application --> Models
    Infrastructure --> Data
    Data --> Models
    Infrastructure --> Models
```

FlowForge.Api and FlowForge.Worker act as composition roots. They configure the services and infrastructure required by their respective processes.

Application projects do not depend on the API.

## Documentation

| Document | Description |
| --- | --- |
| [Architecture](architecture.md) | System structure and component relationships |
| [Design Decisions](decisions.md) | Technical decisions and their reasoning |
| [Project Foundation](development/001-project-foundation.md) | Initial solution setup |
| [Workflow Model](development/002-workflow-model.md) | Workflow entities and relationships |
| [Database Infrastructure](development/003-database-infrastructure.md) | Configuration, migrations and SQL Server tests |
| [Repository and Unit of Work](development/004-repository-unit-of-work.md) | Repository behaviour, transaction scopes, locks and pagination |
| [Workflow Graph Validation](development/005-workflow-graph-validation.md) | Kahn’s algorithm, circular dependencies and scoped service resolution |
| [API Responses and Exception Handling](development/006-api-responses-and-exception-handling.md) | HTTP mapping, error responses and logging |
| [Background Tasks](development/007-background-tasks.md) | Queue, Worker, SQL Server storage and retries |
| [Changelog](development/CHANGELOG.md) | Development history |
