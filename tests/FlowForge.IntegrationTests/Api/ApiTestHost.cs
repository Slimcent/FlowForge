using FlowForge.Api.Middlewares;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FlowForge.IntegrationTests.Api;

internal static class ApiTestHost
{
    internal static async Task<WebApplication> StartAsync(Action<IServiceCollection>? configureServices = null, RequestDelegate? endpoint = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Services.ConfigureLoggerService();
        builder.Services.ConfigureValidators();
        builder.Services.ConfigureControllers().AddApplicationPart(typeof(ApiTestHost).Assembly);
        configureServices?.Invoke(builder.Services);

        WebApplication app = builder.Build();
        app.UseCorrelationId();
        app.ConfigureExceptionHandler();
        app.ConfigureStatusCodePages();
        app.UseRouting();

        if (endpoint is null)
        {
            app.MapControllers();
        }
        else
        {
            app.Run(endpoint);
        }

        await app.StartAsync();
        return app;
    }
}
