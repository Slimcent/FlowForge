# Workflow Graph Validation

`WorkflowGraphService` checks whether a workflow contains a circular dependency. Its `HasCircularDependency` method accepts jobs and dependencies, returns a Boolean and runs synchronously in memory. It does not read the database, modify the input or execute jobs.

## Entity relationship diagram

```mermaid
erDiagram
    WorkflowDefinition ||--o{ JobDefinition : contains
    JobDefinition ||--o{ JobDependency : dependent
    JobDefinition ||--o{ JobDependency : prerequisite

    WorkflowDefinition {
        string Id PK
    }
    JobDefinition {
        string Id PK
        string WorkflowDefinitionId FK
    }
    JobDependency {
        long Id PK
        string WorkflowDefinitionId FK
        string JobDefinitionId FK
        string DependsOnJobDefinitionId FK
    }
```

A dependency links a job to a prerequisite in the same workflow. For example, if Export depends on Collect, `JobDefinitionId` identifies Export and `DependsOnJobDefinitionId` identifies Collect. The graph points from Collect to Export. The database rejects a direct self-dependency, but it cannot detect a cycle across several jobs.

## Class diagram

```mermaid
classDiagram
    class IServiceFactory {
        +GetService~T~() T
    }
    class ServiceFactory {
        -IServiceProvider _services
        +GetService~T~() T
    }
    class IWorkflowGraphService {
        +HasCircularDependency(jobDefinitions, jobDependencies) bool
    }
    class WorkflowGraphService {
        +HasCircularDependency(jobDefinitions, jobDependencies) bool
    }
    IServiceFactory <|.. ServiceFactory
    IWorkflowGraphService <|.. WorkflowGraphService
    ServiceFactory --> IServiceProvider : uses current scope
    IServiceProvider ..> IWorkflowGraphService : resolves
    WorkflowGraphService ..> JobDefinition : reads job IDs
    WorkflowGraphService ..> JobDependency : reads prerequisites
```

The API and Worker call `AddFlowForgeApplication()` to register the factory and graph service as scoped services. `ServiceFactory` uses the current provider's `GetRequiredService<T>()`. A missing registration raises the original container exception. Services receive their own repositories and other direct dependencies through their constructors. The factory resolves other application services when needed.

## Workflow flowchart

```mermaid
flowchart TD
    Start[Count prerequisites and list dependants for each job] --> Queue[Queue jobs with no prerequisites]
    Queue --> Ready{Any jobs in the queue?}
    Ready -->|Yes| Take[Remove one job and count it as processed]
    Take --> Update[Reduce the prerequisite count of each dependant]
    Update --> Add[Queue dependants whose count reaches zero]
    Add --> Ready
    Ready -->|No| Done{Were all jobs processed?}
    Done -->|Yes| Clear[Return false: no cycle]
    Done -->|No| Cycle[Return true: circular dependency]
```

Kahn's algorithm starts with every job that has no prerequisites. A job with several prerequisites joins the queue only after all of them have been processed. If the queue empties with jobs left over, a cycle exists. Some remaining jobs may depend on the cycle without belonging to it.

An empty graph has no cycle. The service expects unique job IDs and both endpoints of every dependency to be present. It rejects null collections with `ArgumentNullException`. Each call builds its own counts, lists and queue, so no state carries over. Time and space are linear in the number of jobs and dependencies.

## Test coverage

The 18 unit cases cover empty and independent graphs, chains, parallel branches, shared prerequisites, disconnected graphs, self-dependencies and cycles of different lengths. They also check null inputs, preservation of entities and collections, and repeated calls.

Four integration cases verify scoped registration, service resolution across scopes and hosts, and the exception for a missing service. They do not need a live database.
