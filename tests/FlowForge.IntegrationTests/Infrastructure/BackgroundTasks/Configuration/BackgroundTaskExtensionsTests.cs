using FlowForge.Infrastructure.BackgroundTasks.Configuration;
using FlowForge.Infrastructure.BackgroundTasks.Implementation;
using FlowForge.Infrastructure.BackgroundTasks.Interfaces;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace FlowForge.IntegrationTests.Infrastructure.BackgroundTasks.Configuration;

public class BackgroundTaskExtensionsTests
{
    private const string ConnectionString = "Server=local;Database=FlowForgeTests;Integrated Security=true";

    [Fact]
    public void OnlyTheWorkerRegistersAHostedServerAndBothHostsRegisterTheSingletonQueue()
    {
        IConfiguration configuration = CreateConfiguration();
        ServiceCollection api = new();
        ServiceCollection worker = new();

        Assert.Same(api, api.AddBackgroundTaskClient(configuration));
        Assert.Same(worker, worker.AddBackgroundTasks(configuration));

        Assert.DoesNotContain(api, descriptor => descriptor.ServiceType == typeof(IHostedService));
        Assert.Single(worker, descriptor => descriptor.ServiceType == typeof(IHostedService));
        foreach (ServiceCollection services in new[] { api, worker })
        {
            ServiceDescriptor queue = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IBackgroundTaskQueue));
            Assert.Equal(typeof(BackgroundTaskQueue), queue.ImplementationType);
            Assert.Equal(ServiceLifetime.Singleton, queue.Lifetime);
            Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IBackgroundJobClient));
        }
    }

    [Fact]
    public void MissingOptionsUseTheReferenceDefaults()
    {
        using ServiceProvider provider = new ServiceCollection().AddBackgroundTasks(CreateConfiguration()).BuildServiceProvider();
        provider.GetRequiredService<IStartupValidator>().Validate();
        BackgroundTaskOptions options = provider.GetRequiredService<IOptions<BackgroundTaskOptions>>().Value;

        Assert.Equal("HangFire", options.SchemaName);
        Assert.Equal(4, options.WorkerCount);
        Assert.Equal(5, options.QueuePollIntervalSeconds);
        Assert.Equal(3, options.RetryAttempts);
        Assert.Equal([10, 30, 60], options.RetryDelaysSeconds);
    }

    [Fact]
    public void ConfiguredRetryDelaysReplaceTheDefaults()
    {
        IConfiguration configuration = CreateConfiguration();
        configuration["BackgroundTasks:SchemaName"] = "Jobs";
        configuration["BackgroundTasks:WorkerCount"] = "2";
        configuration["BackgroundTasks:QueuePollIntervalSeconds"] = "8";
        configuration["BackgroundTasks:RetryAttempts"] = "2";
        configuration["BackgroundTasks:RetryDelaysSeconds:0"] = "3";
        configuration["BackgroundTasks:RetryDelaysSeconds:1"] = "9";

        using ServiceProvider provider = new ServiceCollection().AddBackgroundTasks(configuration).BuildServiceProvider();
        provider.GetRequiredService<IStartupValidator>().Validate();
        BackgroundTaskOptions options = provider.GetRequiredService<IOptions<BackgroundTaskOptions>>().Value;

        Assert.Equal("Jobs", options.SchemaName);
        Assert.Equal(2, options.WorkerCount);
        Assert.Equal(8, options.QueuePollIntervalSeconds);
        Assert.Equal(2, options.RetryAttempts);
        Assert.Equal([3, 9], options.RetryDelaysSeconds);
    }

    [Theory]
    [InlineData("SchemaName", " ", "SchemaName")]
    [InlineData("WorkerCount", "0", "WorkerCount")]
    [InlineData("QueuePollIntervalSeconds", "0", "QueuePollIntervalSeconds")]
    [InlineData("RetryAttempts", "-1", "RetryAttempts")]
    [InlineData("RetryAttempts", "4", "RetryDelaysSeconds")]
    [InlineData("RetryDelaysSeconds:0", "2", "RetryDelaysSeconds")]
    public void InvalidOptionsFailStartupBeforeOpeningSqlServer(string key, string value, string expected)
    {
        IConfiguration configuration = CreateConfiguration();
        configuration[$"BackgroundTasks:{key}"] = value;
        using ServiceProvider provider = new ServiceCollection().AddBackgroundTasks(configuration).BuildServiceProvider();

        OptionsValidationException error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains($"BackgroundTasks:{expected}", error.Message);
    }

    [Fact]
    public void MissingConnectionStringIsRejected()
    {
        IConfiguration configuration = new ConfigurationBuilder().Build();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddBackgroundTasks(configuration));

        Assert.Equal("The connection string 'FlowForge' was not found.", error.Message);
    }

    [Fact]
    public void DatabaseOverridesCanSupplyTheConnectionWithoutAFullConnectionString()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Database:Host"] = "local", ["Database:Name"] = "FlowForgeTests", ["Database:Username"] = "test", ["Database:Password"] = "test" }).Build();
        ServiceCollection services = new();

        Assert.Same(services, services.AddBackgroundTaskClient(configuration));
    }

    private static IConfiguration CreateConfiguration()
    {
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FlowForge"] = ConnectionString }).Build();
    }
}
