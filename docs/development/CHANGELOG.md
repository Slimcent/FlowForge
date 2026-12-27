
# FlowForge Changelog

##  Workflow Model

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
