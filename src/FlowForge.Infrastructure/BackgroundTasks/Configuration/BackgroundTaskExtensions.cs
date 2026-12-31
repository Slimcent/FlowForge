using FlowForge.Infrastructure.BackgroundTasks.Implementation;
using FlowForge.Infrastructure.BackgroundTasks.Interfaces;
using FlowForge.Data.Extensions;
using FlowForge.Models.Configurations;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FlowForge.Infrastructure.BackgroundTasks.Configuration
{
    public static class BackgroundTaskExtensions
    {
        public static IServiceCollection AddBackgroundTasks(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddBackgroundTaskClient(configuration);

            services.AddHangfireServer((provider, options) =>
            {
                options.WorkerCount = provider.GetRequiredService<IOptions<BackgroundTaskOptions>>().Value.WorkerCount;
            });

            return services;
        }

        public static IServiceCollection AddBackgroundTaskClient(this IServiceCollection services, IConfiguration configuration)
        {
            IConfigurationSection section = configuration.GetSection(BackgroundTaskOptions.SectionName);

            services.AddOptions<BackgroundTaskOptions>()
                .Configure(options =>
                {
                    // The configuration binder appends to existing arrays.
                    if (section.GetSection(nameof(BackgroundTaskOptions.RetryDelaysSeconds)).Exists())
                    {
                        options.RetryDelaysSeconds = [];
                    }
                })
                .Bind(section)
                .Validate(options => !string.IsNullOrWhiteSpace(options.SchemaName), "BackgroundTasks:SchemaName is required.")
                .Validate(options => options.WorkerCount > 0, "BackgroundTasks:WorkerCount must be greater than zero.")
                .Validate(options => options.QueuePollIntervalSeconds > 0, "BackgroundTasks:QueuePollIntervalSeconds must be greater than zero.")
                .Validate(options => options.RetryAttempts >= 0, "BackgroundTasks:RetryAttempts cannot be negative.")
                .Validate(options => options.RetryDelaysSeconds.Length >= options.RetryAttempts, "BackgroundTasks:RetryDelaysSeconds must contain at least one delay for each retry attempt.")
                .ValidateOnStart();

            DatabaseConfig? database = configuration.GetSection("Database").Get<DatabaseConfig>();
            string? connectionString = configuration.GetConnectionString(BackgroundTaskOptions.ConnectionStringName);

            if (string.IsNullOrWhiteSpace(connectionString) && string.IsNullOrWhiteSpace(database?.Host) && string.IsNullOrWhiteSpace(database?.Name))
            {
                throw new InvalidOperationException($"The connection string '{BackgroundTaskOptions.ConnectionStringName}' was not found.");
            }

            string effectiveConnectionString = database.BuildConnectionString(connectionString);

            services.AddHangfire((provider, hangfireConfiguration) =>
            {
                BackgroundTaskOptions backgroundTaskOptions = provider.GetRequiredService<IOptions<BackgroundTaskOptions>>().Value;

                hangfireConfiguration
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseSqlServerStorage(effectiveConnectionString, new SqlServerStorageOptions
                    {
                        SchemaName = backgroundTaskOptions.SchemaName,
                        PrepareSchemaIfNecessary = true,
                        CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                        SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                        QueuePollInterval = TimeSpan.FromSeconds(backgroundTaskOptions.QueuePollIntervalSeconds),
                        UseRecommendedIsolationLevel = true,
                        DisableGlobalLocks = true
                    })
                    .UseFilter(new AutomaticRetryAttribute
                    {
                        Attempts = backgroundTaskOptions.RetryAttempts,
                        DelaysInSeconds = backgroundTaskOptions.RetryDelaysSeconds,
                        OnAttemptsExceeded = AttemptsExceededAction.Fail
                    });
            });

            services.AddSingleton<IBackgroundTaskQueue, BackgroundTaskQueue>();

            return services;
        }
    }
}
