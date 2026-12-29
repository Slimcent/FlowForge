using FlowForge.Data.Context;
using FlowForge.Data.Interfaces;
using FlowForge.Data.Repository;
using FlowForge.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FlowForge.UnitTests.Data.Repository;

public class RepositoryValidationTests : IDisposable
{
    private readonly FlowForgeDbContext _context = new(new DbContextOptionsBuilder<FlowForgeDbContext>().UseSqlServer("Server=localhost;Database=FlowForgeModelTest;Integrated Security=true").Options);
    private readonly IRepository<WorkflowDefinition> _repository;

    public RepositoryValidationTests()
    {
        _repository = new Repository<WorkflowDefinition>(_context);
    }

    [Fact]
    public void NullContextIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new Repository<WorkflowDefinition>(null!));
    }

    [Fact]
    public void NegativeQueryBoundsAndMissingLastOrderAreRejectedBeforeExecution()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _repository.GetQueryable(skip: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _repository.GetQueryable(take: -1));
        Assert.Throws<ArgumentNullException>(() => _repository.Last(null!));
        Assert.Empty(_context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task CancelledWritesLeaveTheChangeTrackerUntouched()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        WorkflowDefinition workflow = new() { Name = "Report" };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _repository.AddAsync(workflow, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _repository.AddRangeAsync([workflow], cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _repository.UpdateAsync(workflow, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _repository.UpdateRangeAsync([workflow], cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _repository.DeleteAsync(workflow, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _repository.DeleteRangeAsync([workflow], cancellation.Token));
        Assert.Empty(_context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task CancelledLookupDoesNotReturnAnAlreadyTrackedEntity()
    {
        WorkflowDefinition workflow = _repository.Add(new WorkflowDefinition { Name = "Report" });
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _repository.GetByIdAsync(workflow.Id, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _repository.GetByIdAsync([workflow.Id], cancellation.Token));
        Assert.Equal(EntityState.Added, _context.Entry(workflow).State);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
