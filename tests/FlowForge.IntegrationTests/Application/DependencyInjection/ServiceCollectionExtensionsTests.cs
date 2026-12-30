using FlowForge.Application.DependencyInjection;
using FlowForge.Application.Interfaces;
using FlowForge.Application.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace FlowForge.IntegrationTests.Application.DependencyInjection;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void ApplicationRegistersTheGraphServiceAndFactoryAsScopedServices()
    {
        IServiceCollection services = new ServiceCollection();

        Assert.Same(services, services.AddFlowForgeApplication());
        ServiceDescriptor graph = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IWorkflowGraphService));
        Assert.Equal(typeof(WorkflowGraphService), graph.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, graph.Lifetime);
        ServiceDescriptor factory = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IServiceFactory));
        Assert.Equal(typeof(ServiceFactory), factory.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, factory.Lifetime);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IServiceFactory>());
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IWorkflowGraphService>());
    }

    [Fact]
    public async Task ApiAndWorkerResolveIndependentApplicationServicesWithoutStartingTheHosts()
    {
        WebApplicationBuilder api = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production, ContentRootPath = AppContext.BaseDirectory });
        HostApplicationBuilder worker = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production, ContentRootPath = AppContext.BaseDirectory });
        api.Services.AddFlowForgeApplication();
        worker.Services.AddFlowForgeApplication();

        await using WebApplication application = api.Build();
        using IHost host = worker.Build();
        using IServiceScope apiScope = application.Services.CreateScope();
        using IServiceScope workerScope = host.Services.CreateScope();
        IServiceFactory apiFactory = apiScope.ServiceProvider.GetRequiredService<IServiceFactory>();
        IServiceFactory workerFactory = workerScope.ServiceProvider.GetRequiredService<IServiceFactory>();

        Assert.NotSame(apiFactory, workerFactory);
        Assert.Same(apiScope.ServiceProvider.GetRequiredService<IWorkflowGraphService>(), apiFactory.GetService<IWorkflowGraphService>());
        Assert.Same(workerScope.ServiceProvider.GetRequiredService<IWorkflowGraphService>(), workerFactory.GetService<IWorkflowGraphService>());
        Assert.NotSame(apiFactory.GetService<IWorkflowGraphService>(), workerFactory.GetService<IWorkflowGraphService>());
    }
}
