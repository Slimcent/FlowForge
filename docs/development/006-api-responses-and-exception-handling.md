# API Responses and Exception Handling

The API maps expected service outcomes through `Result<T>` and `ToActionResult(this)`. The exception middleware handles thrown errors separately. Neither changes the workflow schema.

## Entity relationship diagram

The existing workflow relationships are unchanged. The response types are not database entities.

```mermaid
erDiagram
    WorkflowDefinition ||--o{ JobDefinition : contains
    JobDefinition ||--o{ JobDependency : dependent
    JobDefinition ||--o{ JobDependency : prerequisite
```

## Class diagram

```mermaid
classDiagram
    Result~T~ --> ResultStatus : outcome
    ResultActionResultExtensions ..> Result~T~ : maps
    ResultActionResultExtensions ..> BaseController : calls Ok
    BaseController ..> SuccessResponse : wraps 200
    ResultActionResultExtensions ..> ProblemDetails : service failure
    ExceptionMiddleware ..> ProblemDetails : exception or empty error
    ValidationFilter ..> ValidationProblemDetails : field errors
    CorrelationIdMiddleware ..> ILoggerMessage : logs request
    ExceptionMiddleware ..> ILoggerMessage : logs exception
```

## Request flow

```mermaid
flowchart TD
    Start[Assign correlation ID] --> Check{Request valid?}
    Check -->|No| Fields[400 with field errors]
    Check -->|Yes| Service[Call service]
    Service -->|Result| Map[Map outcome to HTTP]
    Service -->|Exception| Handler[Log and return Problem Details]
    Start -->|Empty error response| Pages[Write a status page for 401, 403 or 404]
```

`BaseController` wraps a 200 response in `success` and `data`. A 201 returns the value directly. A 204 has no body.

Service failures use 400, 401, 403, 404 or 409. A missing record keeps its own message. An unknown endpoint has a separate 404 message. Unexpected exceptions return 500 with a generic message, while NLog records the exception.

The middleware writes `application/problem+json` explicitly. Its responses and service failures include the request trace and correlation IDs. FluentValidation groups distinct messages by field and includes the trace ID. The correlation ID is also available in the `X-Correlation-ID` response header.

Unit tests cover result mapping and correlation IDs. In-memory HTTP tests cover response bodies, headers, validation, status pages and exception logging.
