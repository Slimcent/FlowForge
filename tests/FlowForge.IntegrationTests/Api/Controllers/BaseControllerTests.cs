using FlowForge.Api.Controllers;
using FlowForge.Api.Extensions;
using FlowForge.Api.Middlewares;
using FlowForge.Models.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using System.Text.Json;
using Xunit;

namespace FlowForge.IntegrationTests.Api.Controllers;

public class BaseControllerTests
{
    [Fact]
    public async Task OkWrapsTheValueButCreatedAndNoContentDoNot()
    {
        await using WebApplication app = await ApiTestHost.StartAsync();
        using HttpClient client = app.GetTestClient();

        using HttpResponseMessage ok = await client.GetAsync("/api/test/ok");
        Assert.Equal(200, (int)ok.StatusCode);
        Assert.Equal("application/json", ok.Content.Headers.ContentType?.MediaType);
        Assert.True(Guid.TryParseExact(Assert.Single(ok.Headers.GetValues(CorrelationIdMiddleware.CorrelationIdHeaderName)), "N", out _));
        using JsonDocument okBody = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
        Assert.True(okBody.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("value", okBody.RootElement.GetProperty("data").GetString());

        using HttpResponseMessage created = await client.PostAsync("/api/test/create", null);
        Assert.Equal(201, (int)created.StatusCode);
        using JsonDocument createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("value", createdBody.RootElement.GetString());

        using HttpResponseMessage noContent = await client.DeleteAsync("/api/test/delete");
        Assert.Equal(204, (int)noContent.StatusCode);
        Assert.Empty(await noContent.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task MissingResourceAndUnknownRouteKeepTheirOwnDetails()
    {
        await using WebApplication app = await ApiTestHost.StartAsync();
        using HttpClient client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(CorrelationIdMiddleware.CorrelationIdHeaderName, "request-123");

        using HttpResponseMessage missing = await client.GetAsync("/api/test/missing");
        using HttpResponseMessage unknown = await client.GetAsync("/api/unknown");

        Assert.Equal(404, (int)missing.StatusCode);
        Assert.Equal(404, (int)unknown.StatusCode);
        using JsonDocument missingBody = JsonDocument.Parse(await missing.Content.ReadAsStringAsync());
        using JsonDocument unknownBody = JsonDocument.Parse(await unknown.Content.ReadAsStringAsync());
        Assert.Equal("The record was not found.", missingBody.RootElement.GetProperty("detail").GetString());
        Assert.Equal("The requested endpoint was not found.", unknownBody.RootElement.GetProperty("detail").GetString());
        Assert.Equal("request-123", missingBody.RootElement.GetProperty("correlationId").GetString());
        Assert.Equal("request-123", unknownBody.RootElement.GetProperty("correlationId").GetString());
        Assert.Equal("request-123", Assert.Single(missing.Headers.GetValues(CorrelationIdMiddleware.CorrelationIdHeaderName)));
        Assert.Equal("request-123", Assert.Single(unknown.Headers.GetValues(CorrelationIdMiddleware.CorrelationIdHeaderName)));
        Assert.False(missingBody.RootElement.TryGetProperty("success", out _));
        Assert.False(missingBody.RootElement.TryGetProperty("data", out _));
    }
}

[ApiController]
[Route("api/test")]
public sealed class ResponseTestController : BaseController
{
    [HttpGet("ok")]
    public IActionResult Get() => Result<string>.Success("value").ToActionResult(this);

    [HttpPost("create")]
    public IActionResult Create() => Result<string>.Created("value").ToActionResult(this);

    [HttpDelete("delete")]
    public IActionResult Delete() => Result<string>.NoContent().ToActionResult(this);

    [HttpGet("missing")]
    public IActionResult GetMissing() => Result<string>.NotFound("The record was not found.").ToActionResult(this);
}
