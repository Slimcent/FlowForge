using FlowForge.Api.Filters;
using FlowForge.Infrastructure.Logging;
using FlowForge.Models.Results;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Serialization;
using Newtonsoft.Json;
using System.Text.Json.Serialization;

namespace FlowForge.Api.Middlewares;

public static class ServiceExtensions
{
    public static void ConfigureLoggerService(this IServiceCollection services)
    {
        services.AddSingleton<ILoggerMessage, Infrastructure.Logging.LoggerMessage>();
    }

    public static void ConfigureValidators(this IServiceCollection services)
    {
        services.AddScoped<ValidationFilter>();
        services.AddValidatorsFromAssembly(typeof(Result<>).Assembly);
    }

    public static IMvcBuilder ConfigureControllers(this IServiceCollection services)
    {
        return services.AddControllers(options =>
        {
            options.ReturnHttpNotAcceptable = true;
            options.Filters.Add<ValidationFilter>();
            options.Filters.Add(new ProducesAttribute("application/json"));
        }).AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
            options.JsonSerializerOptions.PropertyNamingPolicy = null;
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        }).AddNewtonsoftJson(options =>
        {
            options.SerializerSettings.ContractResolver = new CamelCasePropertyNamesContractResolver();
            options.SerializerSettings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
        });
    }

    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app)
    {
        return app.UseMiddleware<CorrelationIdMiddleware>();
    }
}
