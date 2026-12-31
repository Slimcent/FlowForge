using FlowForge.Api.Middlewares;
using FlowForge.Application.Exceptions;
using FlowForge.Infrastructure.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Xunit;

namespace FlowForge.IntegrationTests.Api.Middlewares;

public class ExceptionMiddlewareTests
{
    private const string CorrelationId = "client-request-123";
    private const string Path = "/api/test";

    [Theory]
    [InlineData(typeof(InvalidDataException), 400, "Bad request", "15.5.1")]
    [InlineData(typeof(ArgumentException), 400, "Bad request", "15.5.1")]
    [InlineData(typeof(InvalidCredentialsException), 401, "Authentication failed", "15.5.2")]
    [InlineData(typeof(NotFoundException), 404, "Resource not found", "15.5.5")]
    [InlineData(typeof(ConflictException), 409, "Conflict", "15.5.10")]
    [InlineData(typeof(InvalidOperationException), 500, "Internal server error", "15.6.1")]
    public async Task ExceptionsReturnProblemDetailsAndLogAtTheExpectedLevel(Type exceptionType, int status, string title, string section)
    {
        const string message = "Failure detail for the test";
        Exception exception = (Exception)Activator.CreateInstance(exceptionType, message)!;
        TestLoggerMessage logger = new();
        await using WebApplication app = await ApiTestHost.StartAsync(services => services.AddSingleton<ILoggerMessage>(logger), context => throw exception);
        using HttpClient client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(CorrelationIdMiddleware.CorrelationIdHeaderName, CorrelationId);

        using HttpResponseMessage response = await client.GetAsync(Path + "?page=2");
        string body = await response.Content.ReadAsStringAsync();
        string detail = status == 500 ? "An unexpected error occurred." : message;
        AssertProblem(response, body, status, title, detail, section);

        if (status == 500)
        {
            Assert.DoesNotContain(message, body);
            Assert.Same(exception, logger.Exception);
            Assert.Null(logger.Warning);
        }
        else
        {
            Assert.Null(logger.Exception);
            Assert.Contains(message, logger.Warning!);
        }
    }

    [Theory]
    [InlineData(401, "Unauthorized", "Authentication is required to access this resource.", "15.5.2")]
    [InlineData(403, "Forbidden", "You do not have permission to access this resource.", "15.5.4")]
    [InlineData(404, "Resource not found", "The requested endpoint was not found.", "15.5.5")]
    public async Task EmptyErrorResponsesReceiveTheStatusCodePage(int status, string title, string detail, string section)
    {
        await using WebApplication app = await ApiTestHost.StartAsync(services => services.AddSingleton<ILoggerMessage>(new TestLoggerMessage()), context =>
        {
            context.Response.StatusCode = status;
            return Task.CompletedTask;
        });
        using HttpClient client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(CorrelationIdMiddleware.CorrelationIdHeaderName, CorrelationId);

        using HttpResponseMessage response = await client.GetAsync(Path);
        string body = await response.Content.ReadAsStringAsync();
        AssertProblem(response, body, status, title, detail, section);
    }

    [Fact]
    public async Task StatusCodePagesKeepExistingErrorBodies()
    {
        await using WebApplication app = await ApiTestHost.StartAsync(services => services.AddSingleton<ILoggerMessage>(new TestLoggerMessage()), async context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsync("Existing response");
        });
        using HttpClient client = app.GetTestClient();

        using HttpResponseMessage response = await client.GetAsync(Path);
        Assert.Equal(404, (int)response.StatusCode);
        Assert.Equal("Existing response", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(204)]
    [InlineData(400)]
    [InlineData(429)]
    [InlineData(500)]
    public async Task OtherEmptyResponsesKeepTheirStatusAndEmptyBody(int status)
    {
        await using WebApplication app = await ApiTestHost.StartAsync(services => services.AddSingleton<ILoggerMessage>(new TestLoggerMessage()), context =>
        {
            context.Response.StatusCode = status;
            return Task.CompletedTask;
        });
        using HttpClient client = app.GetTestClient();

        using HttpResponseMessage response = await client.GetAsync(Path);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    private static void AssertProblem(HttpResponseMessage response, string body, int status, string title, string detail, string section)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(CorrelationId, Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.CorrelationIdHeaderName)));

        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement problem = document.RootElement;
        Assert.Equal(status, problem.GetProperty("status").GetInt32());
        Assert.Equal(title, problem.GetProperty("title").GetString());
        Assert.Equal(detail, problem.GetProperty("detail").GetString());
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-" + section, problem.GetProperty("type").GetString());
        Assert.Equal(Path, problem.GetProperty("instance").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        Assert.Equal(CorrelationId, problem.GetProperty("correlationId").GetString());
    }

    private sealed class TestLoggerMessage : ILoggerMessage
    {
        public string? Warning { get; private set; }
        public Exception? Exception { get; private set; }

        public void LogWarn(string message) => Warning = message;
        public void LogError(Exception exception, string message) => Exception = exception;
        public void LogDebug(string message) { }
        public void LogInfo(string message) { }
        public void LogError(string message) { }
    }
}
