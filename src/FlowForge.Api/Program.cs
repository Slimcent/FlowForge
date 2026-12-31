using FlowForge.Api.Middlewares;
using FlowForge.Application.DependencyInjection;
using FlowForge.Infrastructure.BackgroundTasks.Configuration;
using FlowForge.Data.DependencyInjection;
using FlowForge.Infrastructure.Extensions;
using Hangfire;
using NLog;

namespace FlowForge.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

            LogManager.Setup().LoadConfigurationFromFile(Path.Combine(AppContext.BaseDirectory, "Nlog", "nlog.config"));

            builder.AddLocalEnvironment();

            builder.Services.AddFlowForgeApplication();
            builder.Services.AddFlowForgeData();
            builder.Services.AddBackgroundTaskClient(builder.Configuration);

            builder.Services.ConfigureLoggerService();
            builder.Services.ConfigureValidators();

            builder.Services.ConfigureControllers();
            builder.Services.AddOpenApi();

            WebApplication app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();

                app.UseSwaggerUI(options =>
                {
                    options.SwaggerEndpoint("/openapi/v1.json", "FlowForge API v1");
                });
            }

            app.UseCorrelationId();
            app.ConfigureExceptionHandler();
            app.ConfigureStatusCodePages();

            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseAuthorization();

            if (app.Environment.IsDevelopment())
            {
                app.UseHangfireDashboard("/hangfire");
            }

            app.MapControllers();

            app.Run();
        }
    }
}
