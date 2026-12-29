using System.Data;
using FlowForge.Data.Context;
using FlowForge.Data.Extensions;
using FlowForge.Data.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;
using DataUnitOfWork = FlowForge.Data.UnitOfWork.UnitOfWork;

namespace FlowForge.IntegrationTests.Data.Extensions;

public class DatabaseApplicationLockExtensionsTests
{
    private const string MasterConnection = @"Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=true;Encrypt=false;Pooling=false;Connect Timeout=5";

    [Fact]
    public async Task ApplicationLocksRequireAnActiveTransactionBeforeOpeningAConnection()
    {
        await using FlowForgeDbContext context = new(new DbContextOptionsBuilder<FlowForgeDbContext>().UseSqlServer(MasterConnection).Options);
        await using IUnitOfWork unit = new DataUnitOfWork(context);
        string resource = Guid.NewGuid().ToString("N");

        InvalidOperationException direct = await Assert.ThrowsAsync<InvalidOperationException>(() => context.AcquireApplicationLockAsync(resource, CancellationToken.None));
        InvalidOperationException delegated = await Assert.ThrowsAsync<InvalidOperationException>(() => unit.AcquireApplicationLockAsync(resource, CancellationToken.None));

        Assert.Equal("An active database transaction is required for the application lock.", direct.Message);
        Assert.Equal(direct.Message, delegated.Message);
        Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    [Fact]
    public async Task SqlServerHoldsTheExactResourceUntilCommitOrRollback()
    {
        DbContextOptions<FlowForgeDbContext> options = new DbContextOptionsBuilder<FlowForgeDbContext>().UseSqlServer(MasterConnection).Options;
        await using FlowForgeDbContext context = new(options);
        await using FlowForgeDbContext other = new(options);
        await using IUnitOfWork unit = new DataUnitOfWork(context);
        await using IUnitOfWork contender = new DataUnitOfWork(other);
        string resource = $"CaseSensitive:{Guid.NewGuid():N}";
        await unit.BeginTransactionAsync();
        await contender.BeginTransactionAsync();
        await unit.AcquireApplicationLockAsync(resource, CancellationToken.None);

        await using SqlCommand command = new("SELECT APPLOCK_MODE(N'public', @resource, N'Transaction')", (SqlConnection)context.Database.GetDbConnection(), (SqlTransaction)context.Database.CurrentTransaction!.GetDbTransaction());
        command.Parameters.Add("@resource", SqlDbType.NVarChar, 255).Value = resource;
        Assert.Equal("Exclusive", await command.ExecuteScalarAsync());
        using CancellationTokenSource cancellation = new(TimeSpan.FromSeconds(10));
        await contender.AcquireApplicationLockAsync(resource.ToLowerInvariant(), cancellation.Token);
        await unit.CommitTransactionAsync();
        await contender.AcquireApplicationLockAsync(resource, cancellation.Token);
        await contender.RollbackTransactionAsync();

        await unit.BeginTransactionAsync();
        await unit.AcquireApplicationLockAsync(resource, cancellation.Token);
        await unit.RollbackTransactionAsync();
    }
}
