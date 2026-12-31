# Background Tasks

The contracts, queue and registration live in `FlowForge.Infrastructure/BackgroundTasks`. The API calls `AddBackgroundTaskClient`. Only the Worker calls `AddBackgroundTasks` and runs the Hangfire server.

`IBackgroundTaskQueue.Enqueue` submits a typed request to Hangfire and returns a job ID. SQL Server stores the job until the Worker picks it up, even if the Worker starts later.

## Entity relationship diagram

The workflow model is unchanged. Hangfire manages its own tables in the `HangFire` schema. There is no foreign key from a workflow definition to a queued task.

```mermaid
erDiagram
    WorkflowDefinition ||--o{ JobDefinition : contains
    JobDefinition ||--o{ JobDependency : dependent
    JobDefinition ||--o{ JobDependency : prerequisite
```

## Class diagram

```mermaid
classDiagram
    IBackgroundTaskQueue <|.. BackgroundTaskQueue
    BackgroundTaskQueue --> IBackgroundJobClient : enqueues
    BackgroundTaskExtensions ..> BackgroundTaskOptions : configures
    BackgroundTaskExtensions ..> BackgroundTaskQueue : registers
    BackgroundJobServer ..> IBackgroundTask~TRequest~ : calls ExecuteAsync
```

`EnqueueRange` submits one job per request and returns IDs in input order. Earlier submissions remain queued if a later one fails. The parameterless `IBackgroundTask` is separate from the typed queue contract.

## Task flow

```mermaid
flowchart TD
    A[API submits request] --> B[Hangfire saves the job]
    B --> C[Worker runs the task]
    C --> D{Outcome}
    D -->|Success| E[Completed]
    D -->|Exception| F{Retries left?}
    F -->|Yes| G[Schedule retry]
    G --> C
    F -->|No| H[Failed]
```

Both hosts use Data’s `BuildConnectionString` method for Hangfire and EF Core, so the same database overrides apply. Hangfire prepares its own schema independently of EF Core migrations. The API exposes `/hangfire` only in Development.

The Hangfire server runs four workers and polls the queue every five seconds by default. Failed tasks retry after 10, 30 and 60 seconds. A configured delay list replaces the defaults.

The queue handles individual tasks, not workflow dependencies or recurring jobs. There is no public enqueue endpoint.
