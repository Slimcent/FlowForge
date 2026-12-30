using FlowForge.Application.Interfaces;
using FlowForge.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FlowForge.Application.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFlowForgeApplication(this IServiceCollection services)
    {
        services.AddScoped<IServiceFactory, ServiceFactory>();
        services.AddScoped<IWorkflowGraphService, WorkflowGraphService>();

        return services;
    }
}