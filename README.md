# FlowForge

FlowForge is a workflow orchestration and background job processing platform built with .NET. It is designed to manage workflows, coordinate dependent jobs and support reliable background execution.

The platform is domain-independent and can support document processing, financial report generation, customer onboarding, data processing and other automated business processes.

## Architecture

FlowForge follows a layered architecture with an ASP.NET Core Web API and an independent .NET Worker Service. Both hosts share application services, persistence and infrastructure while running as separate processes.

| Project | Responsibility |
| --- | --- |
| `FlowForge.Api` | HTTP endpoints, middleware and application configuration |
| `FlowForge.Application` | Application services, service interfaces and business logic |
| `FlowForge.Data` | Database context, repositories, Unit of Work and migrations |
| `FlowForge.Models` | Entities, entity configurations, requests, responses and shared models |
| `FlowForge.Infrastructure` | Shared configuration, logging, task contracts and Hangfire registration |
| `FlowForge.Worker` | Background processing host |

Application services use constructor injection for their direct dependencies. A scoped Service Factory resolves other registered services when required.

### Application Architecture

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

    Data --> Database[(SQL Server)]
    Infrastructure -->|Hangfire| Database
```

### Class Diagram

```mermaid
classDiagram
    direction TB

    class IServiceFactory {
        <<interface>>
        +GetService~T~() T
    }

    class ServiceFactory {
        +GetService~T~() T
    }

    class IWorkflowGraphService {
        <<interface>>
        +HasCircularDependency(jobs, dependencies) bool
    }

    class WorkflowGraphService {
        +HasCircularDependency(jobs, dependencies) bool
    }

    class IUnitOfWork {
        <<interface>>
        +GetRepository~TEntity~()
        +SaveChanges()
        +SaveChangesAsync()
        +BeginTransactionAsync()
        +CommitTransactionAsync()
        +RollbackTransactionAsync()
    }

    class UnitOfWork

    class IRepository~TEntity~ {
        <<interface>>
    }

    class Repository~TEntity~

    class FlowForgeDbContext

    IBackgroundTaskQueue <|.. BackgroundTaskQueue
    BackgroundTaskQueue --> IBackgroundJobClient : enqueues
    IServiceFactory <|.. ServiceFactory
    IWorkflowGraphService <|.. WorkflowGraphService
    IUnitOfWork <|.. UnitOfWork
    IRepository <|.. Repository

    UnitOfWork --> IRepository : manages
    UnitOfWork --> FlowForgeDbContext
    Repository --> FlowForgeDbContext

    WorkflowGraphService ..> JobDefinition
    WorkflowGraphService ..> JobDependency

    FlowForgeDbContext --> WorkflowDefinition
    FlowForgeDbContext --> JobDefinition
    FlowForgeDbContext --> JobDependency
```

## Workflow Model

Workflows consist of reusable job definitions and dependency relationships.

| Entity | Description |
| --- | --- |
| `WorkflowDefinition` | Represents a process or business objective |
| `JobDefinition` | Represents an individual operation within a workflow |
| `JobDependency` | Defines a prerequisite relationship between two jobs |

Each job has a unique key within its workflow. Multiple jobs can share the same job type with different configurations.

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

Major entities use string GUID identifiers, while relationship entities use numeric identifiers. Composite foreign keys restrict job dependencies to the same workflow.

## Workflow Orchestration

Workflow dependencies determine job execution order. Independent jobs are eligible for parallel execution, while dependent jobs require their prerequisites to complete successfully.

### Workflow Flow Diagram

An example document processing workflow:

```mermaid
flowchart TD
    A[Validate Document] --> B[Scan Document]
    B --> C[Extract Content]

    C --> D[Classify Document]
    C --> E[Generate Summary]
    C --> F[Extract Metadata]

    D --> G[Index Document]
    E --> G
    F --> G

    G --> H[Send Notification]
```

### Graph Validation

FlowForge uses Kahn's algorithm to detect circular dependencies within workflow definitions.

Graph validation runs entirely in memory without modifying entities or accessing the database. Its time and space complexity are both `O(V + E)`, where `V` represents jobs and `E` represents dependencies.

Database constraints prevent direct self-dependencies, duplicate dependency relationships and dependencies between jobs belonging to different workflows.

## Data Persistence

FlowForge uses Entity Framework Core and SQL Server for relational persistence.

The persistence layer provides:

- Generic repositories
- Scoped Unit of Work
- Explicit transactions and transaction scopes
- SQL Server application locks
- Entity configurations and relational constraints
- Stable pagination
- Database migrations

Repositories within the same Unit of Work share a database context and participate in the same transaction.

## Background Processing

Both hosts use the queue in `FlowForge.Infrastructure`. The API registers the Hangfire client and exposes `/hangfire` only in Development. Only the Worker runs the server. Hangfire stores tasks in SQL Server, retries failures and records the final state.

Workflow dependencies determine when a job is ready. Hangfire does not decide which jobs in a workflow can run together.

## Technology Stack

| Technology | Purpose |
| --- | --- |
| C# / .NET 10 | Application development |
| ASP.NET Core Web API | HTTP API |
| .NET Worker Service | Background process hosting |
| Hangfire | SQL Server job queue and retries |
| Entity Framework Core | Data persistence |
| SQL Server | Relational database |
| OpenAPI / Swagger | API documentation |
| xUnit | Automated testing |
| SQLite | Isolated relational testing |
| SQL Server LocalDB | SQL Server integration testing |

## Solution Structure

```text
FlowForge/
├── src/
│   ├── FlowForge.Api/
│   ├── FlowForge.Application/
│   ├── FlowForge.Data/
│   ├── FlowForge.Infrastructure/
│   │   └── BackgroundTasks/
│   ├── FlowForge.Models/
│   └── FlowForge.Worker/
├── tests/
│   ├── FlowForge.IntegrationTests/
│   └── FlowForge.UnitTests/
├── docs/
│   ├── architecture.md
│   ├── decisions.md
│   └── development/
├── .gitignore
├── FlowForge.slnx
├── LICENSE.txt
└── README.md
```

## Documentation

| Document | Description |
| --- | --- |
| [Architecture](docs/architecture.md) | System architecture and component relationships |
| [Design Decisions](docs/decisions.md) | Technical decisions and their rationale |
| [Development Documentation](docs/development/) | Implementation details |
| [Changelog](docs/development/CHANGELOG.md) | Project changes |

## Licence

FlowForge is licensed under the [MIT License](LICENSE.txt).
