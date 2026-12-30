# Project Foundation

FlowForge has six source projects and two test projects targeting .NET 10. The API and Worker run as separate processes. Both register the same application and data services.

## Solution structure

```text
src/
├── FlowForge.Api
├── FlowForge.Application
├── FlowForge.Data
├── FlowForge.Infrastructure
├── FlowForge.Models
└── FlowForge.Worker

tests/
├── FlowForge.IntegrationTests
└── FlowForge.UnitTests
```

## Project references

The API and Worker reference Application, Data, Infrastructure and Models. Each of those three class libraries references Models, which has no dependencies on other FlowForge projects.

`FlowForge.Application` contains service interfaces and implementations. `FlowForge.Data` contains persistence contracts, repositories, the Unit of Work and the EF Core context. `FlowForge.Infrastructure` provides shared local configuration. The unit test project references Application and Data. The integration test project also references the API, Worker and Infrastructure.

## Foundation

The ASP.NET Core API uses controllers and HTTPS. In Development it exposes OpenAPI at `/openapi/v1.json` and provides Swagger UI. The Worker runs as a hosted service without executing jobs.

The workflow model uses string GUIDs for major entities and `long` identifiers for small relationship records. SQL Server stores the model through EF Core. The [architecture](../architecture.md) describes the project dependencies, and the [changelog](CHANGELOG.md) records each milestone.