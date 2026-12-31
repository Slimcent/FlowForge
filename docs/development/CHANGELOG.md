# FlowForge Changelog

## 07 - Background Tasks

### Added

- Task contracts, a SQL Server-backed Hangfire queue and registration in Infrastructure.
- Configurable retries and a Development-only dashboard.
- [Background Tasks](007-background-tasks.md).

### Changed

- The API registers the client. Only the Worker runs the Hangfire server.

---

## 06 - API Responses and Exception Handling

### Added

- Shared service results and HTTP response mapping.
- Problem Details for exceptions, empty error responses and request validation.
- Correlation IDs, NLog and in-memory HTTP tests.
- [API Responses and Exception Handling](006-api-responses-and-exception-handling.md).

---

## 05 - Workflow Graph Validation

### Added

- In-memory cycle detection with Kahn's algorithm.
- Scoped service factory and graph service registration in the API and Worker.
- 18 graph unit tests and four service registration and resolution integration tests.
- [Workflow Graph Validation](005-workflow-graph-validation.md).

### Changed

- Application service interfaces and implementations now share the Application project.
- Both hosts use the same application registration.

### Removed

- The separate interface project and its references.

---

## 04 - Repository and Unit of Work

### Added

- Generic repository with 49 methods and overloads.
- Scoped Unit of Work and repository caching.
- Explicit transactions and transaction scopes.
- SQL Server application locks.
- Pagination models and query extensions.
- SQLite integration test infrastructure.
- 21 unit tests and 29 integration tests.

### Changed

- Shared persistence service registration.
- SQL Server model test compatibility with SQLite.
- Architecture and persistence documentation.

### Documentation

- [Repository and Unit of Work](004-repository-unit-of-work.md)

---

## 03 - Database Infrastructure

### Added

- Shared Development configuration and scoped SQL Server registration for both hosts.
- Initial migration for workflow definitions, jobs and dependencies.
- Composite foreign keys that prevent dependencies between workflows.
- Connection string, configuration, registration, model and LocalDB tests.

### Fixed

- Updated System.Security.Cryptography.Pkcs and System.Security.Cryptography.Xml to 10.0.16 to address reported dependency vulnerabilities.

### Verification

The Release build completed with zero warnings and errors. All 64 tests passed (26 unit and 38 integration), with no failures or skips. The initial migration was applied to local SQL Server and all three application tables were confirmed. There are no pending model changes. The NuGet vulnerability scan reported no vulnerable packages. Both local `.env` files are ignored and untracked.

### Documentation

- [Database Infrastructure](003-database-infrastructure.md)

---

## 02 - Workflow Model

### Added

- WorkflowDefinition, JobDefinition and JobDependency entities.
- EF Core configurations for all workflow entities.
- Unique job keys within each workflow.
- Unique dependency relationships between jobs.
- Self-dependency prevention constraint.
- Foreign key relationships with restricted deletion.
- Workflow model documentation with entity relationship, class and flow diagrams.

### Changed

- Renamed the FlowForge.Domain directory to FlowForge.Models.
- Updated solution and project references.
- Standardised primary keys across all entities.
- Updated architecture and design decisions.

### Fixed

- Local IIS Express launch port conflict.

### Documentation

- [Workflow Model](002-workflow-model.md)
- [Architecture](../architecture.md)
- [Design Decisions](../decisions.md)

---

## 01 - Project Foundation

### Added

- Project references between FlowForge layers and test projects.

### Changed

- Configured Swagger UI to open automatically during local API development.

### Documentation

- [Project Foundation](001-project-foundation.md)
