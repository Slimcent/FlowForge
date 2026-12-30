# Database Infrastructure

FlowForge stores workflow definitions, jobs and dependencies in SQL Server through Entity Framework Core. The API and Worker share the same registration code. Neither host creates a database, applies migrations or seeds data at startup.

## Configuration

Each host reads its own configuration. In Development, `AddLocalEnvironment()` reads `.env` from the host content root. It ignores blank lines and comments, splits each entry at the first equals sign and converts `__` to `:`. An invalid entry reports its line number without showing the value.

The file is a fallback. Existing sources, including appsettings, environment variables and command-line arguments, take precedence. The loader does not change operating system variables. Git, build and publish outputs exclude the local files.

`ConnectionStrings:FlowForge` supplies the base SQL Server connection string. The `Database` section can override individual settings.

| Setting | Behaviour |
| --- | --- |
| `Database:Host` | Replaces the SQL Server instance. |
| `Database:Name` | Replaces the database name. |
| `Database:Username` and `Database:Password` | Together select SQL Server password authentication. A single override is rejected. |

Blank overrides leave the original settings intact. For example, changing the database name preserves Windows authentication, encryption and the connection timeout. The builder checks the resulting host, database and authentication settings without including credentials in errors.

## Database access

`AddFlowForgeData()` registers a scoped `FlowForgeDbContext`. When a scope first resolves the context, EF Core reads configuration from that host and uses `DatabaseConnStringBuilder` to configure the SQL Server provider. The API and Worker can target the same database without sharing a context.

The Worker is a singleton. Future job processing will use a separate scope rather than injecting a context into the Worker. Job execution is not part of this milestone.

`FlowForgeDbContext` exposes `WorkflowDefinitions`, `JobDefinitions` and `JobDependencies`. It discovers their configurations in `FlowForge.Models` through `ApplyConfigurationsFromAssembly`.

## Entity Relationship Diagram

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

Each table has its own `Id` primary key. Workflows and jobs use string GUIDs. Dependencies use a SQL Server `bigint` identity. The unique index on `(WorkflowDefinitionId, Key)` allows two workflows to use the same job key.

A job also has an alternate key, `(WorkflowDefinitionId, Id)`. Both sides of a dependency reference it:

- `(WorkflowDefinitionId, JobDefinitionId)` identifies the dependent job.
- `(WorkflowDefinitionId, DependsOnJobDefinitionId)` identifies its prerequisite.

Both references use the same workflow ID. If the jobs belong to different workflows, at least one pair cannot match a job. SQL Server therefore rejects the dependency.

A unique index on the two job IDs prevents duplicate dependencies. The check constraint rejects a job depending on itself. It cannot detect a cycle such as A depending on B and B depending on A. The [graph validation service](005-workflow-graph-validation.md) detects those cycles in memory. Restrictive foreign keys prevent deletion of a workflow with jobs or a job referenced by a dependency.

## Class Diagram

```mermaid
classDiagram
    class LocalConfigurationExtensions {
        +AddLocalEnvironment(builder)
    }
    class ServiceCollectionExtensions {
        +AddFlowForgeData(services)
    }
    class DatabaseConfig {
        +string? Host
        +string? Name
        +string? Username
        +string? Password
    }
    class DatabaseConnStringBuilder {
        +BuildConnectionString(configuration, connectionString) string
    }
    class FlowForgeDbContext {
        +DbSet~WorkflowDefinition~ WorkflowDefinitions
        +DbSet~JobDefinition~ JobDefinitions
        +DbSet~JobDependency~ JobDependencies
        #OnModelCreating(modelBuilder)
    }
    LocalConfigurationExtensions ..> ServiceCollectionExtensions : supplies fallback settings
    ServiceCollectionExtensions ..> DatabaseConfig : binds overrides
    ServiceCollectionExtensions ..> DatabaseConnStringBuilder : builds connection string
    DatabaseConnStringBuilder ..> DatabaseConfig : reads overrides
    ServiceCollectionExtensions ..> FlowForgeDbContext : registers per scope
    FlowForgeDbContext ..> WorkflowDefinitionConfiguration : discovers
    FlowForgeDbContext ..> JobDefinitionConfiguration : discovers
    FlowForgeDbContext ..> JobDependencyConfiguration : discovers
```

## Flow Diagram

```mermaid
flowchart TD
    API[FlowForge.Api] --> Local
    Worker[FlowForge.Worker] --> Local
    Local[Load host configuration and Development fallback] --> Register[AddFlowForgeData registers a scoped context]
    Register --> Scope[Resolve FlowForgeDbContext in a scope]
    Scope --> Bind[Read ConnectionStrings:FlowForge and Database overrides]
    Bind --> Build[Build and validate the connection string]
    Build --> Provider[Configure the SQL Server provider]
    Provider --> Model[Apply entity configurations from FlowForge.Models]
    Model --> Query[Query or save changes]
    Query --> SQL[(SQL Server)]
```

## Local development and migrations

The two examples target `(localdb)\MSSQLLocalDB` and `FlowForgeDb` using Windows authentication. From the repository root, these commands create only missing local files:

```powershell
foreach ($hostName in 'Api', 'Worker') {
    $directory = "src/FlowForge.$hostName"
    if (-not (Test-Path "$directory/.env")) {
        Copy-Item "$directory/.env.example" "$directory/.env"
    }
}
```

The migration and model snapshot are in `src/FlowForge.Data/Migrations`. EF Core uses the API as its startup project. Check the effective server and database before applying a migration. The following commands use the existing `InitialCreate` migration and a compatible EF Core 10 CLI:

```powershell
dotnet ef dbcontext info --project src/FlowForge.Data --startup-project src/FlowForge.Api -- --environment Development
dotnet ef migrations list --project src/FlowForge.Data --startup-project src/FlowForge.Api -- --environment Development
```

Only after confirming the intended local instance and `FlowForgeDb`, apply the migration explicitly:

```powershell
dotnet ef database update InitialCreate --project src/FlowForge.Data --startup-project src/FlowForge.Api -- --environment Development
```

SQL Server records applied migrations in `__EFMigrationsHistory`. A matching model snapshot alone does not establish that the database has been updated.

## Testing and verification

```powershell
dotnet test FlowForge.slnx --configuration Release
```

The test folders mirror the source project and its folders. For example, `src/FlowForge.Data/Context` maps to `Data/Context` in the integration test project. The namespace follows the test project and folder path.

| Test file under `tests/` | What it verifies |
| --- | --- |
| `FlowForge.UnitTests/Data/Extensions/DatabaseConnStringBuilderTests.cs` | Connection string overrides, authentication and validation |
| `FlowForge.IntegrationTests/Infrastructure/Extensions/LocalConfigurationExtensionsTests.cs` | Local settings and configuration precedence |
| `FlowForge.IntegrationTests/Data/DependencyInjection/ServiceCollectionExtensionsTests.cs` | Scoped registration and separate API and Worker contexts |
| `FlowForge.IntegrationTests/Data/Context/FlowForgeDbContextModelTests.cs` | EF Core mappings, keys, constraints and the migration snapshot |
| `FlowForge.IntegrationTests/Data/Context/FlowForgeDbContextTests.cs` | Migrations, persistence and constraints on SQL Server LocalDB |

To run only the LocalDB cases without including the model tests:

```powershell
dotnet test tests/FlowForge.IntegrationTests/FlowForge.IntegrationTests.csproj --configuration Release --filter "FullyQualifiedName~FlowForge.IntegrationTests.Data.Context.FlowForgeDbContextTests."
```

Unit tests check connection strings. Configuration, registration and model tests run without a database connection. The SQL Server tests require LocalDB and permission to create test databases. Each test migrates a separate `FlowForgeTests_<guid>` database and removes it only if that test created it. The tests never use the development database.

## Verification results

| Test class | Passed |
| --- | ---: |
| DatabaseConnStringBuilderTests | 26 |
| LocalConfigurationExtensionsTests | 12 |
| ServiceCollectionExtensionsTests | 5 |
| FlowForgeDbContextModelTests | 7 |
| FlowForgeDbContextTests | 14 |
| Total | 64 |

All 26 unit and 38 integration test cases passed locally, with no failures or skipped cases. The Release build completed with zero warnings and errors. The NuGet vulnerability scan reported no vulnerable direct or transitive packages. System.Security.Cryptography.Pkcs and System.Security.Cryptography.Xml resolve to version 10.0.16. All Entity Framework Core packages and the global dotnet-ef CLI tool are aligned at version 10.0.16. No pending model changes were detected following the upgrade.

The `InitialCreate` migration was applied to `FlowForgeDb` on `(localdb)\MSSQLLocalDB`. The migration history confirms it is applied, and the model has no pending changes. SQL Server Object Explorer confirmed the three application tables and the migration history table. Migration logs confirmed creation of the configured constraints and indexes; their live catalogue entries were not independently inspected. Isolated LocalDB tests verified constraint enforcement.

Both local `.env` files are ignored and untracked. The API and Worker build and publish settings exclude them.

An earlier isolated environment could not start LocalDB or access the NuGet advisory feed. The successful local verification supersedes those incomplete results. The host registration tests build both hosts and resolve their contexts without starting the hosts or connecting to SQL Server.

Workflow validation, cycle detection, repositories, Unit of Work and background execution remain outside this milestone.
