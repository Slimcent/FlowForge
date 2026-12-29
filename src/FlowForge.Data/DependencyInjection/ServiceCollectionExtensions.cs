using FlowForge.Data.Context;
using FlowForge.Data.Extensions;
using FlowForge.Data.Interfaces;
using FlowForge.Models.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FlowForge.Data.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFlowForgeData(this IServiceCollection services)
    {
        services.TryAddScoped<IUnitOfWork, UnitOfWork.UnitOfWork>();
        services.AddDbContext<FlowForgeDbContext>((provider, options) =>
        {
            IConfiguration configuration = provider.GetRequiredService<IConfiguration>();

            DatabaseConfig? database = configuration.GetSection("Database").Get<DatabaseConfig>();

            options.UseSqlServer(database.BuildConnectionString(configuration.GetConnectionString("FlowForge")));
        });

        return services;
    }
}