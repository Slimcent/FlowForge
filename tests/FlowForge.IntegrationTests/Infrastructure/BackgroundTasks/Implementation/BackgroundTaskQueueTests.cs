using FlowForge.Infrastructure.BackgroundTasks.Configuration;
using FlowForge.Infrastructure.BackgroundTasks.Interfaces;
using Hangfire;
using Hangfire.States;
using Hangfire.Storage;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace FlowForge.IntegrationTests.Infrastructure.BackgroundTasks.Implementation;

public class BackgroundTaskQueueTests
{
    private const string MasterConnection = @"Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=true;Encrypt=false;Pooling=false;Connect Timeout=5";

    [Fact]
    public async Task ClientQueuesARequestBeforeTheWorkerStartsAndTheWorkerCompletesIt()
    {
        string databaseName = $"FlowForgeTests_{Guid.NewGuid():N}";
        await using SqlConnection master = new(MasterConnection);
        await master.OpenAsync();
        await using SqlCommand create = new($"CREATE DATABASE [{databaseName}]", master);
        await create.ExecuteNonQueryAsync();

        try
        {
            // The database override must also apply to Hangfire, not just EF Core.
            SqlConnectionStringBuilder connection = new(MasterConnection) { InitialCatalog = $"FlowForgeTests_{Guid.NewGuid():N}" };
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FlowForge"] = connection.ConnectionString,
                ["Database:Name"] = databaseName,
                ["BackgroundTasks:SchemaName"] = "FlowForgeJobs",
                ["BackgroundTasks:QueuePollIntervalSeconds"] = "1",
                ["BackgroundTasks:WorkerCount"] = "1",
                ["BackgroundTasks:RetryAttempts"] = "0"
            }).Build();

            await using ServiceProvider client = new ServiceCollection().AddBackgroundTaskClient(configuration).BuildServiceProvider();
            IBackgroundTaskQueue queue = client.GetRequiredService<IBackgroundTaskQueue>();
            Assert.Same(queue, client.GetRequiredService<IBackgroundTaskQueue>());
            string token = Guid.NewGuid().ToString("N");
            string jobId = queue.Enqueue<TestTask, TestRequest>(new TestRequest(token));
            IMonitoringApi monitoring = client.GetRequiredService<JobStorage>().GetMonitoringApi();
            Assert.Equal(EnqueuedState.StateName, monitoring.JobDetails(jobId).History.First().StateName);
            Assert.Empty(monitoring.Servers());
            await using SqlCommand schema = new($"SELECT schema_id FROM [{databaseName}].sys.schemas WHERE name = N'FlowForgeJobs'", master);
            Assert.NotNull(await schema.ExecuteScalarAsync());

            HostApplicationBuilder builder = Host.CreateApplicationBuilder();
            TaskCompletionSource<string> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            builder.Services.AddSingleton(completion);
            builder.Services.AddScoped<TestTask>();
            builder.Services.AddBackgroundTasks(configuration);
            using IHost worker = builder.Build();
            await worker.StartAsync();
            try
            {
                Assert.Equal(token, await completion.Task.WaitAsync(TimeSpan.FromSeconds(30)));
                using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(15));
                while (monitoring.JobDetails(jobId).History.First().StateName != SucceededState.StateName)
                {
                    await Task.Delay(100, timeout.Token);
                }

                Assert.Equal(1, Assert.Single(monitoring.Servers()).WorkersCount);
            }
            finally
            {
                await worker.StopAsync();
            }
        }
        finally
        {
            await using SqlCommand drop = new($"DROP DATABASE [{databaseName}]", master);
            await drop.ExecuteNonQueryAsync();
        }
    }

    public sealed record TestRequest(string Value);

    public sealed class TestTask : IBackgroundTask<TestRequest>
    {
        private readonly TaskCompletionSource<string> _completion;

        public TestTask(TaskCompletionSource<string> completion)
        {
            _completion = completion;
        }

        public Task ExecuteAsync(TestRequest request)
        {
            _completion.SetResult(request.Value);
            return Task.CompletedTask;
        }
    }
}
