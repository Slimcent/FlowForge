# FlowForge Design Decisions

## Layered Architecture

FlowForge keeps application service interfaces and implementations together in `FlowForge.Application`. This lets both hosts use the same services without a separate contracts project. Repository and Unit of Work interfaces remain in `FlowForge.Data` with their implementations.

Services take their own repositories and other direct dependencies through the constructor and keep them in private readonly fields. The scoped `IServiceFactory` resolves other application services through the current provider. It does not create a new scope or replace constructor injection.

The planned flow for requests that need persistence is:

```mermaid
flowchart TD
    A[Controller] --> B[Application service interface]
    B --> C[Application service]
    C --> D[Unit of Work and repositories]
    D --> E[Database Context]
    E --> F[(SQL Server)]
```

This separates HTTP handling, application logic and persistence, making the application easier to maintain and test.

## Simple Application Architecture

FlowForge consists of an ASP.NET Core Web API and an independent .NET Worker Service.

The initial architecture avoids microservices and unnecessary infrastructure. Additional service boundaries will only be introduced when there is a clear requirement.

This keeps the focus on workflow orchestration, job execution and reliable background processing.

## SQL Server and Entity Framework Core

SQL Server is the relational database for FlowForge, with Entity Framework Core handling database access and persistence.

Workflows, jobs, dependencies and execution records require reliable relationships, transactions, constraints and concurrency control.

SQL Server provides these capabilities and integrates naturally with the .NET ecosystem.

## Shared database configuration

The API and Worker use the same local configuration loader and SQL Server registration. Each host reads its own settings. The Development `.env` file supplies fallback values, so it cannot override deployment settings.

Configuration is resolved when a scope requests the database context. This keeps the context out of the singleton Worker and avoids creating another service provider during registration. Migrations run explicitly, independently of host startup.

## Models

Entities, entity configurations, DTOs, enums and common models are maintained in FlowForge.Models.

```text
FlowForge.Models/
├── Configurations/
├── Dtos/
│   ├── Requests/
│   └── Responses/
├── Entities/
├── Enums/
├── GlobalMessage/
└── Pagination/
```

Entity configurations are separated from entity classes and use the EF Core Fluent API.

Keeping configurations alongside their corresponding entities makes database mappings, constraints and relationships easier to maintain.

FlowForge.Models does not depend on other FlowForge projects or the SQL Server provider.

## Data and Infrastructure Separation

FlowForge.Data is responsible for database access and persistence.

Its responsibilities include:

- Database context
- Database connection management
- Database migrations

Repository and Unit of Work contracts sit alongside their implementations in `FlowForge.Data`. One Unit of Work shares a context across repositories in a scope, so a transaction can cover changes to more than one entity type. Explicit transaction scopes roll back if the caller does not commit.

The [repository and Unit of Work](development/004-repository-unit-of-work.md) notes describe the different save behaviours and the caller-supplied SQL Server lock names.

FlowForge.Infrastructure provides the Development configuration loader and the API logger. Messaging, caching and external services remain planned.

Separating these responsibilities keeps database operations independent of other infrastructure concerns.

## Identifier Strategy

Every database table has its own primary key named `Id`.

Major entities use string GUIDs.

```csharp
public string Id { get; set; } = Guid.NewGuid().ToString();
```

Examples include:

- WorkflowDefinition
- JobDefinition
- WorkflowExecution
- JobExecution

GUIDs allow identifiers to be generated independently and shared between the API, database, messaging system and Worker.

Smaller internal records and relationship entities use numeric identifiers where distributed identification is unnecessary.

```csharp
public long Id { get; set; }
```

JobDependency is an example of a relationship entity with a numeric identifier.

Composite unique indexes and alternate keys enforce additional constraints without replacing the primary Id.

## Generic Workflow Engine

FlowForge is independent of any specific business domain.

The engine manages workflows, jobs, dependencies, executions, failures and retries without implementing domain-specific job behaviour.

The same engine can support different processes, including:

- Document processing
- Customer onboarding
- Financial report generation
- Data processing
- Notification delivery

Specific job behaviour is handled separately through job handlers.

## Workflow Model

WorkflowDefinition represents a process or objective.

JobDefinition represents an individual task within that workflow.

JobDependency represents a prerequisite relationship between two jobs.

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

Dependencies allow jobs to execute in the required order while supporting parallel execution of independent jobs.

The workflow model is implemented. Scheduling and execution will be introduced in later milestones.

## Workflow Definitions and Executions

Workflow definitions describe what is executed, while execution records describe what happens during an individual run.

Future execution entities will track job status, attempts, failures and completion timestamps.

Keeping definitions separate from execution records allows the same workflow to run multiple times independently without mixing configuration with runtime state.

## Job Keys and Job Types

Each job has a unique key within its workflow.

The job key identifies a particular task, while JobType identifies the type of operation performed by its handler.

Multiple jobs can use the same job type with different keys and configurations.

For example, a customer onboarding workflow may contain two email jobs.

| Key | JobType |
| --- | --- |
| send-welcome-email | SendEmail |
| send-confirmation-email | SendEmail |

Both jobs can use the same handler while performing different tasks.

## Workflow Validation

`WorkflowGraphService` uses Kahn's algorithm to detect cycles before a workflow can be scheduled. It processes jobs with no remaining prerequisites first. If the queue empties before every job has been processed, the graph contains a cycle. The check is synchronous and does not change the supplied entities.

SQL Server enforces unique job keys, valid references and unique dependency pairs. Both dependency foreign keys use the job alternate key `(WorkflowDefinitionId, Id)`, so a dependency cannot link jobs from different workflows. A check constraint prevents direct self-dependencies, but not cycles involving several jobs.

The [graph validation service](development/005-workflow-graph-validation.md) checks only for cycles. Required workflow details, job configuration and the minimum job count remain separate validation rules.

## Worker Service

Background jobs will execute through a separate .NET Worker Service.

The API and Worker run as independent processes.

This allows long-running jobs to execute without keeping HTTP requests open and makes it possible to scale background processing independently.

## Job Handlers

Job handlers will implement the behaviour associated with each job type.

```mermaid
flowchart TD
    A[JobDefinition] --> B[JobType]
    B --> C[Job Handler]
    C --> D[Execute Job]
    D --> E[Execution Result]
```

The workflow engine determines when a job is ready, while the handler determines how the job is executed.

This separation allows new job types to be introduced without changing the core workflow engine.

## RabbitMQ

RabbitMQ will handle communication between the application and independent workers.

```mermaid
flowchart LR
    A[Application] --> B[RabbitMQ]
    B --> C[Worker]
    C --> D[Job Handler]
```

Messaging will be introduced when distributed background execution is implemented.

It is not required for the initial workflow model or database infrastructure.

## Testing

FlowForge separates unit tests from integration tests.

Unit tests cover connection strings, repository validation, pagination and workflow graphs. Graph tests use in-memory jobs and dependencies without a database.

Integration tests cover database operations, model metadata, configuration, scoped service resolution and dependency registration. The API tests use an in-memory server without a database.

Repository and transaction tests use isolated in-memory SQLite databases. The migration and constraint tests use a separate LocalDB database for each case. The SQL Server lock test uses a unique resource in LocalDB without changing the schema. None of these tests use `FlowForgeDb`.

## Failure Handling

FlowForge distinguishes between application, database and background execution failures.

Application services can return `Result<T>` for expected outcomes. Controllers translate them to HTTP without catching exceptions. The global handler logs unexpected failures and keeps internal details out of the response. The job and messaging policies below are planned.

| Failure | Handling |
| --- | --- |
| Expected application failure | `Result<T>` mapped to HTTP |
| Unexpected exception | Global exception handling and logging |
| Database operation failure | Transaction rollback |
| Transient job failure | Retry with backoff |
| Permanent job failure | Mark job as failed |
| Repeated message failure | Dead-letter queue |
| Worker crash | Recovery or requeue |
| Duplicate message | Idempotency |
| Database and message consistency | Transactional outbox |

Dependent jobs only become ready when all their prerequisites complete successfully.

Cancellation is treated separately from failure.

This approach avoids unnecessary retries, inconsistent workflow state and duplicate side effects.
