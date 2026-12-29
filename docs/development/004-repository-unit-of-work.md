# Repository and Unit of Work

FlowForge uses generic repositories and a Unit of Work to manage database operations. The API and Worker share the same persistence infrastructure through `AddFlowForgeData()`.

Each Unit of Work maintains a single database context and caches repositories by entity type.

## Entity Relationship Diagram

```mermaid
erDiagram
    WorkflowDefinition ||--o{ JobDefinition : contains
    JobDefinition ||--o{ JobDependency : dependent
    JobDefinition ||--o{ JobDependency : prerequisite
```

The repository works with the existing entities and their relationships without introducing new tables or migrations. Primary keys are resolved through EF Core metadata.

## Class Diagram

```mermaid
classDiagram
    IUnitOfWork <|.. UnitOfWork
    IRepository~TEntity~ <|.. Repository~TEntity~
    IUnitOfWorkTransaction <|.. TransactionScope

    UnitOfWork --> FlowForgeDbContext : shares
    UnitOfWork --> Repository~TEntity~ : caches
    UnitOfWork --> TransactionScope : manages
    Repository~TEntity~ --> FlowForgeDbContext : queries and saves
    Repository~TEntity~ ..> PaginationExtensions
    Repository~TEntity~ ..> RequestParameters
    PaginationExtensions ..> PagedList~TEntity~
    PagedList~TEntity~ --> MetaData
    PagedResponse~TEntity~ --> MetaData
    UnitOfWork ..> DatabaseApplicationLockExtensions
```

The repository and Unit of Work contracts and implementations reside in `FlowForge.Data`, while the pagination models reside in `FlowForge.Models`.

## Repository

The generic repository provides 49 methods and overloads covering entity creation, updates, deletion, filtering, ordering, pagination, projections and aggregate operations.

Synchronous writes stage changes in the shared context, while asynchronous writes save changes when applicable. Read operations use no tracking by default, except key-based lookups.

## Unit of Work

The Unit of Work coordinates repositories, manages transactions and controls persistence through a shared database context.

Saving changes and committing a transaction are separate operations. Changes made through different repositories can participate in the same transaction.

## Flow Diagram

```mermaid
flowchart TD
    A[Begin transaction] --> B[Repository operations]
    B --> C{Write method}
    C -->|Synchronous| D[Stage changes]
    C -->|Asynchronous| E[Save changes]
    D --> E
    E --> F{Commit?}
    F -->|Yes| G[Commit transaction]
    F -->|No| H[Roll back transaction]
    H --> I[Clear tracked changes]
```

Uncommitted transaction scopes roll back their active transaction and clear tracked changes when disposed. Explicit rollback does not clear the change tracker.

Transaction scopes are intended to be completed and disposed sequentially.

## Application Locks

SQL Server application locks provide exclusive access to logical resources within a transaction. Resource names are supplied by the caller and remain unchanged. Locks are released when the transaction commits or rolls back.

## Pagination

Pagination supports database queries and in-memory collections.

| Setting | Value |
|---|---:|
| First page | 1 |
| Minimum page size | 1 |
| Default page size | 10 |
| Maximum page size | 100 |

Database pagination uses approved sorting and primary key ordering to keep results deterministic. Counting and page retrieval are separate queries.

The cursor response model provides a foundation for future cursor-based pagination.

## Testing

SQLite provides isolated relational testing for repository and transaction operations. SQL Server LocalDB covers migrations, database constraints and application locks.

SQL Server remains the production database provider.

| Test category | Passed |
|---|---:|
| Unit tests | 47 |
| Integration tests | 67 |
| Total | 114 |

All tests pass with no failures or skipped cases.