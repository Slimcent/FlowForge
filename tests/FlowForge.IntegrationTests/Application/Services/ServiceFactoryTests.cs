using FlowForge.Application.DependencyInjection;
using FlowForge.Application.Interfaces;
using FlowForge.Application.Services;
using FlowForge.Data.Context;
using FlowForge.Data.DependencyInjection;
using FlowForge.Data.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FlowForge.IntegrationTests.Application.Services;

public class ServiceFactoryTests
{
    [Fact]
    public void ApplicationRegistersOneFactoryAndResolvesServicesFromItsOwnScope()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FlowForge"] = "Server=localhost;Database=FlowForgeModelTest;Integrated Security=true" }).Build();
        IServiceCollection services = new ServiceCollection().AddSingleton(configuration).AddFlowForgeApplication().AddFlowForgeData();

        ServiceDescriptor registration = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IServiceFactory));
        Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);
        Assert.Equal(typeof(ServiceFactory), registration.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IWorkflowGraphService)).Lifetime);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();

        IServiceFactory factory = first.ServiceProvider.GetRequiredService<IServiceFactory>();
        IServiceFactory otherFactory = second.ServiceProvider.GetRequiredService<IServiceFactory>();
        Assert.Same(factory, first.ServiceProvider.GetRequiredService<IServiceFactory>());
        Assert.NotSame(factory, otherFactory);
        Assert.Same(first.ServiceProvider.GetRequiredService<IWorkflowGraphService>(), factory.GetService<IWorkflowGraphService>());
        Assert.NotSame(factory.GetService<IWorkflowGraphService>(), otherFactory.GetService<IWorkflowGraphService>());
        Assert.Same(provider.GetRequiredService<IConfiguration>(), factory.GetService<IConfiguration>());
        Assert.Same(factory.GetService<IConfiguration>(), otherFactory.GetService<IConfiguration>());
        Assert.Same(first.ServiceProvider, factory.GetService<IServiceProvider>());
        Assert.Same(first.ServiceProvider.GetRequiredService<FlowForgeDbContext>(), factory.GetService<FlowForgeDbContext>());
        Assert.Same(factory.GetService<FlowForgeDbContext>(), factory.GetService<FlowForgeDbContext>());
        Assert.NotSame(factory.GetService<FlowForgeDbContext>(), otherFactory.GetService<FlowForgeDbContext>());
        Assert.Same(first.ServiceProvider.GetRequiredService<IUnitOfWork>(), factory.GetService<IUnitOfWork>());
        Assert.NotSame(factory.GetService<IUnitOfWork>(), otherFactory.GetService<IUnitOfWork>());
    }

    [Fact]
    public void MissingServiceThrowsTheContainerException()
    {
        IServiceCollection services = new ServiceCollection().AddFlowForgeApplication();
        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope scope = provider.CreateScope();
        IServiceFactory factory = scope.ServiceProvider.GetRequiredService<IServiceFactory>();

        InvalidOperationException expected = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<Uri>());
        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() => factory.GetService<Uri>());

        Assert.Equal(expected.Message, actual.Message);
    }
}
