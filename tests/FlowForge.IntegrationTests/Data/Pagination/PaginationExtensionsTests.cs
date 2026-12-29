using Microsoft.EntityFrameworkCore;
using FlowForge.Data.Context;
using FlowForge.Data.Pagination;
using FlowForge.Data.Interfaces;
using FlowForge.Data.Repository;
using FlowForge.IntegrationTests.Data.Context;
using FlowForge.Models.Entities;
using FlowForge.Models.Pagination;
using Xunit;

namespace FlowForge.IntegrationTests.Data.Pagination;

public class PaginationExtensionsTests
{
    [Fact]
    public async Task RequestedPageFiltersBeforeCountingAndUsesApprovedSortWithStableTies()
    {
        using SqliteTestDatabase database = new();
        ReadCommandObserver observer = new();
        await using FlowForgeDbContext context = database.CreateContext(observer);
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        repository.AddRange([
            new WorkflowDefinition { Id = "b", Name = "Same" },
            new WorkflowDefinition { Id = "a", Name = "Same" },
            new WorkflowDefinition { Id = "c", Name = "Later" },
            new WorkflowDefinition { Id = "d", Name = "Excluded", Active = false }
        ]);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        TestParameters parameters = new() { PageNumber = 2, PageSize = 1, OrderBy = "name-desc", SearchTerm = "ignored" };
        using CancellationTokenSource cancellation = new();

        PagedList<WorkflowDefinition> page = await repository.GetQueryable().AsNoTracking().Where(entity => entity.Active).GetPagedItems(parameters, x => x.Id, x => x.OrderByDescending(entity => entity.Name), cancellation.Token);

        Assert.Equal("b", Assert.Single(page).Id);
        Assert.Equal(3, page.MetaData.TotalCount);
        Assert.Equal(3, page.MetaData.TotalPages);
        Assert.Equal(2, observer.Reads);
        Assert.Equal(cancellation.Token, observer.Token);
        Assert.Empty(context.ChangeTracker.Entries());

        PagedList<WorkflowDefinition> empty = await repository.GetQueryable().Where(entity => entity.Name == "Missing").GetPagedItems(new TestParameters(), x => x.Id);
        Assert.Empty(empty);
        Assert.Equal(0, empty.MetaData.TotalCount);
        Assert.Equal(0, empty.MetaData.TotalPages);

        PagedList<WorkflowDefinition> byId = await repository.GetQueryable().Where(x => x.Active).GetPagedItems(new TestParameters { PageNumber = 2, PageSize = 1 }, x => x.Id);
        Assert.Equal("b", Assert.Single(byId).Id);

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.GetQueryable().GetPagedItems(parameters, x => x.Id, x => x.OrderByDescending(entity => entity.Name), cancellation.Token));
    }

    [Fact]
    public async Task RequestedPageRejectsUnapprovedSortBeforeExecutingQueries()
    {
        using SqliteTestDatabase database = new();
        ReadCommandObserver observer = new();
        await using FlowForgeDbContext context = database.CreateContext(observer);
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);

        await Assert.ThrowsAsync<ArgumentException>(() => repository.GetPagedItemsAsync(new TestParameters { OrderBy = "Name DESC" }));
        Assert.Equal(0, observer.Reads);
    }

    [Fact]
    public async Task RepositoryUsesOnlyApprovedSortsAndAppendsThePrimaryKey()
    {
        using SqliteTestDatabase database = new();
        ReadCommandObserver observer = new();
        await using FlowForgeDbContext context = database.CreateContext(observer);
        IRepository<WorkflowDefinition> repository = new Repository<WorkflowDefinition>(context);
        repository.AddRange([
            new WorkflowDefinition { Id = "b", Name = "Same" },
            new WorkflowDefinition { Id = "a", Name = "Same" },
            new WorkflowDefinition { Id = "c", Name = "Later" },
            new WorkflowDefinition { Id = "d", Name = "Excluded", Active = false }
        ]);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        Dictionary<string, Func<IQueryable<WorkflowDefinition>, IOrderedQueryable<WorkflowDefinition>>> approved = new()
        {
            ["name-desc"] = query => query.OrderByDescending(x => x.Name)
        };
        TestParameters request = new() { PageNumber = 2, PageSize = 1, OrderBy = " name-desc " };

        PagedList<WorkflowDefinition> page = await repository.GetPagedItemsAsync(request, x => x.Active, approved);
        Assert.Equal("b", Assert.Single(page).Id);
        Assert.Equal(3, page.MetaData.TotalCount);
        Assert.Equal(3, page.MetaData.TotalPages);
        Assert.Equal(2, observer.Reads);
        Assert.Empty(context.ChangeTracker.Entries());

        request.OrderBy = "unknown";
        await Assert.ThrowsAsync<ArgumentException>(() => repository.GetPagedItemsAsync(request, approvedSorts: approved));
        Assert.Equal(2, observer.Reads);
        request.OrderBy = null;
        PagedList<WorkflowDefinition> defaultPage = await repository.GetPagedItemsAsync(request);
        Assert.Equal("b", Assert.Single(defaultPage).Id);
        Assert.Equal(4, defaultPage.MetaData.TotalCount);
        Assert.Equal(4, observer.Reads);
    }

    private sealed class TestParameters : RequestParameters
    {
    }
}
