# Workflow Model

## Overview

A workflow represents a process or objective accomplished through a collection of jobs and their dependencies.

Each job performs a specific task, while dependencies determine the order in which jobs execute. Independent jobs can run in parallel, and a dependent job becomes ready when all its prerequisites have completed successfully.

## Entities

### WorkflowDefinition

Represents a workflow, such as document processing, customer onboarding or financial report generation.

| Property | Type | Description |
| --- | --- | --- |
| Id | string | Unique workflow identifier |
| Name | string | Workflow name |
| Description | string? | Workflow description |
| Active | bool | Indicates whether the workflow is active |
| CreatedAt | DateTimeOffset | Creation timestamp |
| UpdatedAt | DateTimeOffset? | Last modification timestamp |

### JobDefinition

Represents an individual task within a workflow.

| Property | Type | Description |
| --- | --- | --- |
| Id | string | Unique job identifier |
| WorkflowDefinitionId | string | Parent workflow |
| Key | string | Unique job key within the workflow |
| Name | string | Job name |
| Description | string? | Job description |
| JobType | string | Identifies the job handler type |
| Configuration | string? | Job-specific configuration |
| CreatedAt | DateTimeOffset | Creation timestamp |
| UpdatedAt | DateTimeOffset? | Last modification timestamp |

Multiple jobs can use the same job type with different keys and configurations.

### JobDependency

Represents a prerequisite relationship between two jobs.

| Property | Type | Description |
| --- | --- | --- |
| Id | long | Unique dependency identifier |
| WorkflowDefinitionId | string | Workflow shared by both jobs |
| JobDefinitionId | string | Dependent job |
| DependsOnJobDefinitionId | string | Prerequisite job |

If Job B depends on Job A, Job B can only execute after Job A completes successfully.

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

## Class Diagram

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

## Workflow Flow Diagram

The following example illustrates a document processing workflow.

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

Classification, summarisation and metadata extraction can run independently after content extraction. Indexing depends on all three jobs, while notification depends on successful indexing.

This diagram represents the intended execution behaviour. Job scheduling and execution are not yet implemented.

## Entity Configurations

Entity configurations are maintained in `FlowForge.Models/Configurations` using the EF Core Fluent API.

| Constraint | Description |
| --- | --- |
| Primary keys | Every entity has its own Id |
| Job key uniqueness | Each job key is unique within its workflow |
| Dependency uniqueness | A dependency cannot be defined twice between the same pair of jobs |
| Self-dependency | A job cannot depend on itself |
| Workflow membership | Both jobs must belong to the same workflow |
| Foreign keys | Jobs and dependencies reference existing records |
| Restricted deletion | Referenced workflows and jobs cannot be deleted |

Both dependency references use the job alternate key `(WorkflowDefinitionId, Id)`. A single workflow ID must match both jobs, so a link between different workflows cannot satisfy both foreign keys.

The [database infrastructure](003-database-infrastructure.md) milestone includes these constraints in the initial migration, applied locally. SQL Server integration tests verified the relevant constraint enforcement.

## Workflow Validation

The database check prevents direct self-dependencies. The [graph validation service](005-workflow-graph-validation.md) detects cycles in memory, including those involving several jobs. Job configuration and the minimum job count remain separate validation rules.

## Workflow Execution

Workflow and job definitions describe what is executed. Execution records will separately track workflow runs, job status, attempts and failures.

This separation allows the same workflow to be executed multiple times without mixing definition data with runtime state.
