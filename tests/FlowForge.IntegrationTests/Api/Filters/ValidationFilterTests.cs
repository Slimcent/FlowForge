using FlowForge.Api.Controllers;
using FlowForge.Api.Middlewares;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace FlowForge.IntegrationTests.Api.Filters;

public class ValidationFilterTests
{
    [Fact]
    public async Task InvalidRequestReturnsDistinctFieldErrorsInsteadOfRunningTheAction()
    {
        await using WebApplication app = await ApiTestHost.StartAsync(services => services.AddScoped<IValidator<ValidationTestRequest>, ValidationTestRequestValidator>());
        using HttpClient client = app.GetTestClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/test/validation", new ValidationTestRequest());
        Assert.Equal(400, (int)response.StatusCode);
        Assert.True(response.Headers.Contains(CorrelationIdMiddleware.CorrelationIdHeaderName));
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement problem = document.RootElement;
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal("Validation failed.", problem.GetProperty("title").GetString());
        Assert.Equal("One or more validation errors occurred.", problem.GetProperty("detail").GetString());
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", problem.GetProperty("type").GetString());
        Assert.Equal("/api/test/validation", problem.GetProperty("instance").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        Assert.False(problem.TryGetProperty("correlationId", out _));

        JsonProperty field = Assert.Single(problem.GetProperty("errors").EnumerateObject());
        Assert.Equal("Name", field.Name, ignoreCase: true);
        JsonElement error = Assert.Single(field.Value.EnumerateArray());
        Assert.Equal("Name is required.", error.GetString());
    }

    [Fact]
    public async Task ValidRequestReachesTheAction()
    {
        await using WebApplication app = await ApiTestHost.StartAsync(services => services.AddScoped<IValidator<ValidationTestRequest>, ValidationTestRequestValidator>());
        using HttpClient client = app.GetTestClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/test/validation", new ValidationTestRequest { Name = "Report" });
        Assert.Equal(200, (int)response.StatusCode);
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Report", document.RootElement.GetProperty("data").GetString());
    }

    private sealed class ValidationTestRequestValidator : AbstractValidator<ValidationTestRequest>
    {
        public ValidationTestRequestValidator()
        {
            RuleFor(request => request.Name).NotEmpty().WithMessage("Name is required.");
            RuleFor(request => request.Name).NotEmpty().WithMessage("Name is required.");
        }
    }
}

public sealed class ValidationTestRequest
{
    public string? Name { get; set; }
}

[ApiController]
[Route("api/test/validation")]
public sealed class ValidationTestController : BaseController
{
    [HttpPost]
    public IActionResult Post([FromBody] ValidationTestRequest request) => Ok(request.Name);
}
