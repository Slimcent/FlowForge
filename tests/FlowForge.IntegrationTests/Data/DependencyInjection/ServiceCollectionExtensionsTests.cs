using FlowForge.Infrastructure.BackgroundTasks.Configuration;
using FlowForge.Data.Context;
using FlowForge.Data.DependencyInjection;
using FlowForge.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace FlowForge.IntegrationTests.Data.DependencyInjection;

public class ServiceCollectionExtensionsTests
{
    private const string ConnectionString = "Server=local;Database=FlowForgeDb;Integrated Security=true;Connect Timeout=60";

    [Fact]
    public void RegistrationDefersConfigurationUntilTheContextIsResolved()
    {
        ServiceCollection services = new();
        Assert.Same(services, services.AddFlowForgeData());
        ServiceDescriptor registration = Assert.Single(services, x => x.ServiceType == typeof(FlowForgeDbContext));
        Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FlowForge"] = ConnectionString }).Build();
        services.AddSingleton(configuration);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();

        FlowForgeDbContext context = first.ServiceProvider.GetRequiredService<FlowForgeDbContext>();
        Assert.Same(context, first.ServiceProvider.GetRequiredService<FlowForgeDbContext>());
        Assert.NotSame(context, second.ServiceProvider.GetRequiredService<FlowForgeDbContext>());
        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", context.Database.ProviderName);
        Assert.Equal("FlowForgeDb", context.Database.GetDbConnection().Database);
    }

    [Theory]
    [InlineData(null, "SQL Server host")]
    [InlineData("Server=local;Integrated Security=true", "database name")]
    [InlineData("Server=local;Database=db;Password=private-sample", "requires a username and password")]
    public void InvalidConfigurationFailsWhenResolvingTheContext(string? connection, string message)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FlowForge"] = connection }).Build();
        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddFlowForgeData();

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope scope = provider.CreateScope();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<FlowForgeDbContext>());

        Assert.Contains(message, error.Message);
        Assert.DoesNotContain("private-sample", error.ToString());
    }

    [Fact]
    public async Task ApiAndWorkerResolveIndependentContextsForTheSameDatabase()
    {
        WebApplicationBuilder api = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production, ContentRootPath = AppContext.BaseDirectory });
        HostApplicationBuilder worker = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production, ContentRootPath = AppContext.BaseDirectory });

        foreach (IHostApplicationBuilder builder in new IHostApplicationBuilder[] { api, worker })
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FlowForge"] = ConnectionString,
                ["Database:Host"] = "override",
                ["Database:Name"] = "reports",
                ["Database:Username"] = "",
                ["Database:Password"] = ""
            });
            builder.AddLocalEnvironment();
            builder.Services.AddFlowForgeData();
        }

        int hostedServices = worker.Services.Count(descriptor => descriptor.ServiceType == typeof(IHostedService));
        worker.Services.AddBackgroundTasks(worker.Configuration);
        Assert.Equal(hostedServices + 1, worker.Services.Count(descriptor => descriptor.ServiceType == typeof(IHostedService)));
        await using WebApplication application = api.Build();
        using IHost host = worker.Build();
        using IServiceScope apiScope = application.Services.CreateScope();
        using IServiceScope workerScope = host.Services.CreateScope();
        FlowForgeDbContext apiContext = apiScope.ServiceProvider.GetRequiredService<FlowForgeDbContext>();
        FlowForgeDbContext workerContext = workerScope.ServiceProvider.GetRequiredService<FlowForgeDbContext>();

        Assert.NotSame(apiContext, workerContext);
        Assert.Equal(apiContext.Database.GetConnectionString(), workerContext.Database.GetConnectionString());
        SqlConnectionStringBuilder settings = new(workerContext.Database.GetConnectionString());
        Assert.Equal("override", settings.DataSource);
        Assert.Equal("reports", settings.InitialCatalog);
        Assert.True(settings.IntegratedSecurity);
        Assert.Equal(60, settings.ConnectTimeout);
    }
}
