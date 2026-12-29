using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using FlowForge.Data.Context;
using FlowForge.Data.Interfaces;
using FlowForge.Data.Repository;
using FlowForge.Models.Entities;
using FlowForge.IntegrationTests.Data.Context;
using Xunit;

namespace FlowForge.IntegrationTests.Data.Repository;

public class RepositoryTests
{
    [Fact]
    public async Task EntityWritesSaveTrackedAndDetachedChangesAndDeleteCollectionsOnce()
    {
        using SqliteTestDatabase database = new();
        WorkflowDefinitionSaveObserver observer = new();
        await using FlowForgeDbContext context = database.CreateContext(observer);
        await using FlowForgeDbContext reader = database.CreateContext();
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        WorkflowDefinition first = new() { Name = "First", Description = "Keep" };
        WorkflowDefinition second = new() { Name = "Second" };
        WorkflowDefinition third = new() { Name = "Third" };
        await repository.AddRangeAsync([first, second, third]);

        DateTimeOffset createdAt = first.CreatedAt;
        first.Name = "Edited";
        Assert.Same(first, await repository.UpdateAsync(first));
        Assert.False(observer.DescriptionModified);
        context.Entry(third).State = EntityState.Detached;
        second.Name = "Tracked update";
        third.Name = "Detached update";
        int savesBeforeBatch = observer.Count;
        await repository.UpdateRangeAsync([second, third]);

        Assert.Equal(savesBeforeBatch + 1, observer.Count);
        Assert.Equal(["Detached update", "Edited", "Tracked update"], (await repository.SelectAsync(x => x.Name)).Order());
        WorkflowDefinition stored = await reader.WorkflowDefinitions.AsNoTracking().SingleAsync(x => x.Id == first.Id);
        Assert.Equal("Keep", stored.Description);
        Assert.Equal(createdAt, stored.CreatedAt);

        Assert.True(await repository.DeleteAsync(first));
        savesBeforeBatch = observer.Count;
        await repository.DeleteRangeAsync([second, third]);
        Assert.Equal(savesBeforeBatch + 1, observer.Count);
        Assert.False(await reader.WorkflowDefinitions.AnyAsync());
    }

    [Fact]
    public async Task DetachedCollectionUpdateRejectsARecordDeletedByAnotherContext()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using FlowForgeDbContext competingContext = database.CreateContext();
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        WorkflowDefinition workflow = await repository.AddAsync(new WorkflowDefinition { Name = "Original" });
        context.ChangeTracker.Clear();
        WorkflowDefinition detached = (await repository.GetSingleByAsync(x => x.Id == workflow.Id))!;
        WorkflowDefinition competing = await competingContext.WorkflowDefinitions.SingleAsync(x => x.Id == detached.Id);
        competingContext.WorkflowDefinitions.Remove(competing);
        await competingContext.SaveChangesAsync();

        detached.Description = "Stale update";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => repository.UpdateRangeAsync([detached]));

        Assert.False(await competingContext.WorkflowDefinitions.AnyAsync(x => x.Id == detached.Id));
    }

    private sealed class WorkflowDefinitionSaveObserver : SaveChangesInterceptor
    {
        public int Count { get; private set; }
        public bool DescriptionModified { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<WorkflowDefinition>[] changes = eventData.Context!.ChangeTracker.Entries<WorkflowDefinition>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
            if (changes.Length > 0)
            {
                Count++;
                DescriptionModified = changes.Any(x => x.Property(x => x.Description).IsModified);
            }

            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task AsynchronousWritesPersistEachOperation()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        await using FlowForgeDbContext reader = database.CreateContext();
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        WorkflowDefinition first = new() { Name = "First" };
        WorkflowDefinition second = new() { Name = "Second" };
        WorkflowDefinition third = new() { Name = "Third" };

        Assert.Same(first, await repository.AddAsync(first));
        Assert.Equal("First", (await reader.WorkflowDefinitions.AsNoTracking().SingleAsync()).Name);
        await repository.AddRangeAsync([second, third]);
        Assert.Equal(3, await reader.WorkflowDefinitions.CountAsync());

        Assert.Same(first, await repository.UpdateAsync(first.Id, entity => entity.Name = "Edited"));
        Assert.Equal("Edited", (await reader.WorkflowDefinitions.AsNoTracking().SingleAsync(x => x.Id == first.Id)).Name);
        Assert.Equal(2, await repository.UpdateRangeAsync(x => x.Id != first.Id, x => x.Name = "Batch"));
        Assert.Equal(2, await reader.WorkflowDefinitions.CountAsync(x => x.Name == "Batch"));

        Assert.True(await repository.DeleteAsync(x => x.Id == first.Id));
        Assert.False(await repository.DeleteAsync(x => x.Id == first.Id));
        Assert.False(await reader.WorkflowDefinitions.AnyAsync(x => x.Id == first.Id));
        Assert.True(await repository.DeleteByIdAsync(second.Id));
        Assert.False(await reader.WorkflowDefinitions.AnyAsync(x => x.Id == second.Id));
        Assert.Equal(1, await repository.DeleteRangeAsync(x => x.Name == "Batch"));
        Assert.False(await reader.WorkflowDefinitions.AnyAsync());
    }

    [Fact]
    public async Task SynchronousWritesAndAsynchronousReadsLeaveChangesStaged()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        WorkflowDefinition existing = repository.Add(new WorkflowDefinition { Name = "Original" });
        WorkflowDefinition removed = repository.Add(new WorkflowDefinition { Name = "Remove" });
        await context.SaveChangesAsync();

        WorkflowDefinition added = repository.Add(new WorkflowDefinition { Name = "Added" });
        WorkflowDefinition ranged = new() { Name = "Ranged" };
        repository.AddRange([ranged]);
        existing.Name = "Edited";
        repository.UpdateRange([existing]);
        repository.Delete(removed);

        Assert.Equal("Original", (await repository.GetSingleByAsync(x => x.Id == existing.Id))!.Name);
        Assert.Equal(2, (await repository.GetByAsync()).Count);
        Assert.True(await repository.AnyAsync(x => x.Id == removed.Id));
        Assert.Equal(2, await repository.CountAsync());
        Assert.Equal(EntityState.Added, context.Entry(added).State);
        Assert.Equal(EntityState.Added, context.Entry(ranged).State);
        Assert.Equal(EntityState.Modified, context.Entry(existing).State);
        Assert.Equal(EntityState.Deleted, context.Entry(removed).State);

        await context.SaveChangesAsync();
        Assert.Equal(3, await repository.CountAsync());
    }

    [Fact]
    public async Task PaginationAndLastUseStableOrderingAndValidateBounds()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        repository.AddRange([
            new WorkflowDefinition { Id = "b", Name = "Same" },
            new WorkflowDefinition { Id = "a", Name = "Same" },
            new WorkflowDefinition { Id = "c", Name = "First" }
        ]);
        context.SaveChanges();

        (IReadOnlyList<WorkflowDefinition> items, long totalCount) = await repository.GetPagedItemsAsync(2, 1, orderBy: query => query.OrderBy(entity => entity.Name));
        Assert.Equal("a", Assert.Single(items).Id);
        Assert.Equal(3, totalCount);
        Assert.Equal("b", (await repository.LastAsync(query => query.OrderBy(entity => entity.Name)))!.Id);
        Assert.Equal("b", repository.Last(query => query.OrderBy(entity => entity.Name))!.Id);
        Assert.Equal(["a", "b"], repository.GetBy(entity => entity.Name == "Same", take: 2).Select(entity => entity.Id));
        Assert.Equal(2, repository.GetBy(skip: 1).Count);
        Assert.Equal(["a", "b", "c"], repository.GetAll(orderBy: query => query.OrderBy(x => x.Id)).Select(x => x.Id));
        Assert.Empty((await repository.GetPagedItemsAsync(4, 1)).Items);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.GetPagedItemsAsync(0, 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.GetPagedItemsAsync(int.MaxValue, 2));
    }

    [Fact]
    public async Task IncludesLoadRelatedEntitiesAndSplitQueriesIssueSeparateCommands()
    {
        using SqliteTestDatabase database = new();
        ReadCommandObserver observer = new();
        await using FlowForgeDbContext context = database.CreateContext(observer);
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        WorkflowDefinition workflow = new() { Name = "Report" };
        workflow.JobDefinitions.Add(new JobDefinition { WorkflowDefinitionId = workflow.Id, Key = "collect", Name = "Collect", JobType = "Read" });
        repository.Add(workflow);
        context.SaveChanges();
        context.ChangeTracker.Clear();

        WorkflowDefinition loaded = Assert.Single(await repository.GetByAsSplitQueryAsync(x => x.Id == workflow.Id, include: query => query.Include(x => x.JobDefinitions)));
        Assert.Single(loaded.JobDefinitions);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(2, observer.Reads);

        WorkflowDefinition tracked = repository.GetSingleBy(x => x.Id == workflow.Id, include: query => query.Include(nameof(WorkflowDefinition.JobDefinitions)), tracking: true)!;
        JobDefinition job = Assert.Single(tracked.JobDefinitions);
        Assert.Same(tracked, repository.GetById(workflow.Id));
        Assert.NotEmpty(context.ChangeTracker.Entries());

        IRepository<JobDefinition> jobs = new Repository<JobDefinition>(context);
        Assert.Same(job, await jobs.GetByIdAsync(job.Id));
        Assert.Same(job, await jobs.GetByIdAsync([job.Id]));
        Assert.Same(tracked, await repository.GetSingleByAsSplitQueryAsync(x => x.Id == workflow.Id, include: query => query.Include(x => x.JobDefinitions), tracking: true));
    }

    [Fact]
    public async Task ProjectionAggregatesAndQueryCancellationUseTheProvider()
    {
        using SqliteTestDatabase database = new();
        ReadCommandObserver observer = new();
        await using FlowForgeDbContext context = database.CreateContext(observer);
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        repository.AddRange([new WorkflowDefinition { Name = "One" }, new WorkflowDefinition { Name = "Two", Active = false }]);
        context.SaveChanges();
        Assert.True(repository.Any(entity => !entity.Active));
        Assert.Equal(1, repository.Count(entity => entity.Active));
        Assert.Equal("One", Assert.Single(await repository.SelectAsync(entity => entity.Active, entity => entity.Name)));
        Assert.Equal(2, await repository.SumAsync(entity => entity.Name.Length - 1, entity => entity.Active));
        Assert.Equal(6L, await repository.SumAsync(entity => (long)entity.Name.Length));
        Assert.Equal(3m, await repository.SumAsync(entity => (decimal)entity.Name.Length, entity => entity.Active));

        using CancellationTokenSource cancellation = new();
        Assert.True(await repository.AnyAsync(cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, observer.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.GetAllAsync(cancellationToken: cancellation.Token));
    }

    [Fact]
    public async Task KeyArrayOverloadsFindUpdateAndDeleteOnlyExistingRows()
    {
        using SqliteTestDatabase database = new();
        await using FlowForgeDbContext context = database.CreateContext();
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        WorkflowDefinition existing = await repository.AddAsync(new WorkflowDefinition { Name = "Existing" });
        object?[] key = [existing.Id];
        object?[] missing = [Guid.NewGuid().ToString()];

        Assert.Same(existing, repository.GetById(key));
        Assert.Same(existing, await repository.GetByIdAsync(key));
        Assert.Same(existing, await repository.UpdateAsync(key, x => x.Name = "Edited"));
        Assert.Null(await repository.UpdateAsync(missing, x => x.Name = "Missing"));
        Assert.False(await repository.DeleteByIdAsync(missing));
        Assert.True(await repository.DeleteByIdAsync(key));
        Assert.Null(await repository.GetByIdAsync(existing.Id));
        Assert.False(repository.DeleteById(key));
    }

    [Fact]
    public void SynchronousDeletesStageOnlyMatchingRecords()
    {
        using SqliteTestDatabase database = new();
        using FlowForgeDbContext context = database.CreateContext();
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        WorkflowDefinition first = new() { Name = "First" };
        WorkflowDefinition second = new() { Name = "Second" };
        repository.AddRange([first, second, new WorkflowDefinition { Name = "Batch" }, new WorkflowDefinition { Name = "Batch" }]);
        context.SaveChanges();

        Assert.False(repository.Delete(x => x.Name == "Missing"));
        Assert.True(repository.Delete(x => x.Id == first.Id));
        Assert.True(repository.DeleteById(second.Id));
        Assert.Equal(2, repository.DeleteRange(x => x.Name == "Batch"));
        Assert.Equal(4, repository.Count());
        Assert.Equal(4, context.SaveChanges());
        Assert.False(repository.Any());
    }
}
