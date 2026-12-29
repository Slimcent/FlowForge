using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using FlowForge.Data.Context;
using FlowForge.Data.DependencyInjection;
using FlowForge.Data.Interfaces;
using FlowForge.Models.Entities;
using FlowForge.IntegrationTests.Data.Context;
using Xunit;
using DataUnitOfWork = FlowForge.Data.UnitOfWork.UnitOfWork;

namespace FlowForge.IntegrationTests.Data.UnitOfWork;

public class UnitOfWorkTests
{
    [Fact]
    public void RegistrationSharesScopeAndContextAcrossRepositories()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:FlowForge"] = "Server=localhost;Database=FlowForgeModelTest;Integrated Security=true" }).Build();
        using ServiceProvider provider = new ServiceCollection().AddSingleton(configuration).AddFlowForgeData().BuildServiceProvider(validateScopes: true);
        using IServiceScope scope = provider.CreateScope();
        using IServiceScope anotherScope = provider.CreateScope();

        IUnitOfWork unit = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        Assert.Same(unit, scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.NotSame(unit, anotherScope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        IRepository<WorkflowDefinition> workflows = unit.GetRepository<WorkflowDefinition>();
        Assert.Same(workflows, unit.GetRepository<WorkflowDefinition>());
        Assert.NotSame(workflows, anotherScope.ServiceProvider.GetRequiredService<IUnitOfWork>().GetRepository<WorkflowDefinition>());
        Assert.True(unit.UsesSqlServer);
        Assert.False(unit.HasActiveTransaction);
        Assert.False(unit.HasSerializableTransaction);

        WorkflowDefinition workflow = workflows.Add(new WorkflowDefinition { Name = "Report" });
        JobDefinition job = unit.GetRepository<JobDefinition>().Add(new JobDefinition { WorkflowDefinitionId = workflow.Id, Key = "test", Name = "Test", JobType = "Read" });
        FlowForgeDbContext context = scope.ServiceProvider.GetRequiredService<FlowForgeDbContext>();
        Assert.Equal(EntityState.Added, context.Entry(workflow).State);
        Assert.Equal(EntityState.Added, context.Entry(job).State);
    }

    [Fact]
    public async Task SaveAndCommitAreSeparateOperations()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        await unit.BeginTransactionAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => unit.BeginTransactionAsync());

        WorkflowDefinition workflow = unit.GetRepository<WorkflowDefinition>().Add(new WorkflowDefinition { Name = "Commit" });
        unit.GetRepository<JobDefinition>().Add(new JobDefinition { WorkflowDefinitionId = workflow.Id, Key = "test", Name = "Test", JobType = "Read" });
        Assert.Equal(2, await unit.SaveChangesAsync());
        Assert.NotNull(context.Database.CurrentTransaction);
        await unit.CommitTransactionAsync();

        Assert.Null(context.Database.CurrentTransaction);
        await using FlowForgeDbContext reader = database.CreateContext();
        Assert.Equal("Commit", (await reader.WorkflowDefinitions.SingleAsync()).Name);
        Assert.Equal("test", (await reader.JobDefinitions.SingleAsync(x => x.Key == "test")).Key);
        await Assert.ThrowsAsync<InvalidOperationException>(() => unit.CommitTransactionAsync());
    }

    [Fact]
    public async Task RollbackDiscardsDatabaseWritesAndAllowsAnotherTransaction()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        await unit.RollbackTransactionAsync();
        await unit.BeginTransactionAsync();
        unit.GetRepository<WorkflowDefinition>().Add(new WorkflowDefinition { Name = "Rollback" });
        Assert.Equal(1, unit.SaveChanges());

        await unit.RollbackTransactionAsync();
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Empty(context.WorkflowDefinitions.AsNoTracking());
        await unit.BeginTransactionAsync();
        await unit.RollbackTransactionAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RepositoryAsyncWritesShareTheTransactionAndPersistOnlyOnCommit(bool commit)
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        await using (IUnitOfWorkTransaction transaction = await unit.BeginTransactionScopeAsync(IsolationLevel.Serializable))
        {
            WorkflowDefinition workflow = new() { Name = "Scoped write" };
            unit.GetRepository<JobDefinition>().Add(new JobDefinition { WorkflowDefinitionId = workflow.Id, Key = "shared", Name = "Shared context", JobType = "Read" });
            await unit.GetRepository<WorkflowDefinition>().AddAsync(workflow);
            Assert.NotNull(context.Database.CurrentTransaction);
            Assert.True(unit.HasActiveTransaction);
            Assert.True(unit.HasSerializableTransaction);
            Assert.True(await context.WorkflowDefinitions.AnyAsync());
            Assert.True(await context.JobDefinitions.AnyAsync(x => x.Key == "shared"));
            if (commit)
            {
                await transaction.CommitAsync();
            }
        }

        Assert.Null(context.Database.CurrentTransaction);
        Assert.False(unit.HasActiveTransaction);
        Assert.False(unit.HasSerializableTransaction);
        Assert.Equal(commit, await context.WorkflowDefinitions.AnyAsync());
        Assert.Equal(commit, await context.JobDefinitions.AnyAsync(x => x.Key == "shared"));
        if (!commit)
        {
            Assert.Empty(context.ChangeTracker.Entries());
        }

        await using IUnitOfWorkTransaction next = await unit.BeginTransactionScopeAsync(IsolationLevel.Serializable);
        await next.CommitAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisposingAUnitRollsBackItsTransactionAndPreservesScopeContext(bool asynchronous)
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        await unit.BeginTransactionAsync();
        unit.GetRepository<WorkflowDefinition>().Add(new WorkflowDefinition { Name = "Dispose" });
        await unit.SaveChangesAsync();

        if (asynchronous)
        {
            await unit.DisposeAsync();
        }
        else
        {
            unit.Dispose();
        }

        Assert.Null(context.Database.CurrentTransaction);
        Assert.Empty(context.WorkflowDefinitions.AsNoTracking());
        Assert.Throws<ObjectDisposedException>(() => unit.GetRepository<WorkflowDefinition>());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => unit.AcquireApplicationLockAsync("resource", CancellationToken.None));
    }

    [Fact]
    public async Task FailedCommitReleasesTransactionAndPropagatesTheFailure()
    {
        using SqliteTestDatabase database = new();
        FailingCommit interceptor = new();
        await using FlowForgeDbContext context = database.CreateContext(interceptor);
        await using DataUnitOfWork unit = new(context);
        await unit.BeginTransactionAsync();
        unit.GetRepository<WorkflowDefinition>().Add(new WorkflowDefinition { Name = "Failed commit" });
        await unit.SaveChangesAsync();
        interceptor.Fail = true;

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => unit.CommitTransactionAsync());
        Assert.Equal("Commit rejected by test interceptor.", error.Message);
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Empty(context.WorkflowDefinitions.AsNoTracking());
        await unit.BeginTransactionAsync();
        await unit.RollbackTransactionAsync();
    }

    [Fact]
    public async Task CommitRejectsAnOwnedTransactionAlreadyRolledBackThroughTheContext()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        await unit.BeginTransactionAsync();
        unit.GetRepository<WorkflowDefinition>().Add(new WorkflowDefinition { Name = "Rolled back" });
        await unit.SaveChangesAsync();
        await context.Database.CurrentTransaction!.RollbackAsync();

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => unit.CommitTransactionAsync());

        Assert.Equal("The owned transaction is no longer active on the context.", error.Message);
        Assert.False(unit.HasActiveTransaction);
        Assert.False(await context.WorkflowDefinitions.AnyAsync());
        await unit.BeginTransactionAsync();
        await unit.RollbackTransactionAsync();
    }

    [Fact]
    public async Task ExecutionStrategyReturnsTheResultAndPreservesExceptions()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        Assert.False(unit.UsesSqlServer);

        int saved = await unit.ExecuteWithStrategyAsync(async () =>
        {
            await using IUnitOfWorkTransaction transaction = await unit.BeginTransactionScopeAsync(IsolationLevel.Serializable);
            unit.GetRepository<WorkflowDefinition>().Add(new WorkflowDefinition { Name = "Report" });
            int count = await unit.SaveChangesAsync();
            await transaction.CommitAsync();
            return count;
        });

        Assert.Equal(1, saved);
        Assert.False(unit.HasActiveTransaction);
        Assert.Equal(1, await context.WorkflowDefinitions.CountAsync());
        InvalidOperationException failure = new("Rejected");
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => unit.ExecuteWithStrategyAsync(() => Task.FromException<int>(failure))));
    }

    [Fact]
    public async Task ExternalTransactionsCannotBeReplacedOrCommittedByTheUnit()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        await using IDbContextTransaction external = await context.Database.BeginTransactionAsync();

        Assert.True(unit.HasActiveTransaction);
        await Assert.ThrowsAsync<InvalidOperationException>(() => unit.BeginTransactionAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => unit.CommitTransactionAsync());
        await unit.RollbackTransactionAsync();
        Assert.Same(external, context.Database.CurrentTransaction);
        await external.RollbackAsync();
    }

    [Fact]
    public async Task CancelledSaveLeavesChangesStagedUntilDiscarded()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        IRepository<WorkflowDefinition> repository = unit.GetRepository<WorkflowDefinition>();
        WorkflowDefinition workflow = repository.Add(new WorkflowDefinition { Name = "Cancelled" });
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => unit.SaveChangesAsync(cancellation.Token));
        Assert.Equal(EntityState.Added, context.Entry(workflow).State);
        unit.DiscardChanges();
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.False(await repository.AnyAsync());
        Assert.Same(repository, unit.GetRepository<WorkflowDefinition>());
    }

    [Fact]
    public async Task CompletedAndReplacedScopesCannotCommitAnotherTransaction()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        await using IUnitOfWorkTransaction completed = await unit.BeginTransactionScopeAsync(IsolationLevel.Serializable);
        await completed.CommitAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => completed.CommitAsync());

        await using IUnitOfWorkTransaction stale = await unit.BeginTransactionScopeAsync(IsolationLevel.Serializable);
        await unit.RollbackTransactionAsync();
        await using IUnitOfWorkTransaction current = await unit.BeginTransactionScopeAsync(IsolationLevel.Serializable);
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => stale.CommitAsync());

        Assert.Equal("The transaction scope is no longer active.", error.Message);
        Assert.True(unit.HasActiveTransaction);
        await current.CommitAsync();
        Assert.False(unit.HasActiveTransaction);
    }

    [Fact]
    public async Task FailedRepositoryWriteRollsBackEarlierWritesInTheScope()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using DataUnitOfWork unit = new(context);
        await using (IUnitOfWorkTransaction transaction = await unit.BeginTransactionScopeAsync(IsolationLevel.Serializable))
        {
            await unit.GetRepository<WorkflowDefinition>().AddAsync(new WorkflowDefinition { Name = "First" });
            JobDefinition invalid = new() { WorkflowDefinitionId = Guid.NewGuid().ToString(), Name = "Invalid", Key = "missing", JobType = "Read" };
            await Assert.ThrowsAsync<DbUpdateException>(() => unit.GetRepository<JobDefinition>().AddAsync(invalid));
        }

        Assert.False(unit.HasActiveTransaction);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.False(await context.WorkflowDefinitions.AnyAsync());
        Assert.False(await context.JobDefinitions.AnyAsync());
    }

    [Fact]
    public void RegistrationPreservesAnExistingUnitOfWorkRegistration()
    {
        ServiceCollection services = new();
        services.AddScoped<IUnitOfWork, DataUnitOfWork>();
        ServiceDescriptor original = Assert.Single(services);

        services.AddFlowForgeData();

        Assert.Same(original, Assert.Single(services, item => item.ServiceType == typeof(IUnitOfWork)));
    }

    private sealed class FailingCommit : DbTransactionInterceptor
    {
        public bool Fail { get; set; }

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            Fail ? ValueTask.FromException<InterceptionResult>(new InvalidOperationException("Commit rejected by test interceptor.")) : ValueTask.FromResult(result);
    }
}
