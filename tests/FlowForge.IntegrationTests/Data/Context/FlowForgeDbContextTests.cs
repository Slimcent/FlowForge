using FlowForge.Data.Context;
using FlowForge.Models.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FlowForge.IntegrationTests.Data.Context;

public class FlowForgeDbContextTests : IAsyncLifetime
{
    private const string MasterConnection = @"Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=true;Encrypt=false;Pooling=false;Connect Timeout=5";
    private readonly string _databaseName = $"FlowForgeTests_{Guid.NewGuid():N}";
    private bool _created;

    public async Task InitializeAsync()
    {
        await using SqlConnection master = new(MasterConnection);
        await master.OpenAsync();

        // Only a successful CREATE for this test grants permission to clean up its database.
        await using SqlCommand create = new($"CREATE DATABASE [{_databaseName}]", master);
        await create.ExecuteNonQueryAsync();
        _created = true;

        await using FlowForgeDbContext context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (!_created)
        {
            return;
        }

        await using SqlConnection master = new(MasterConnection);
        await master.OpenAsync();
        await using SqlCommand drop = new($"DROP DATABASE [{_databaseName}]", master);
        await drop.ExecuteNonQueryAsync();
    }

    private FlowForgeDbContext CreateContext()
    {
        SqlConnectionStringBuilder connection = new(MasterConnection) { InitialCatalog = _databaseName };
        return new FlowForgeDbContext(new DbContextOptionsBuilder<FlowForgeDbContext>().UseSqlServer(connection.ConnectionString).Options);
    }

    [Fact]
    public async Task LocalDbAcceptsConnectionsAndAppliesOnlyTheInitialMigration()
    {
        await using FlowForgeDbContext context = CreateContext();

        Assert.True(await context.Database.CanConnectAsync());
        Assert.Equal(_databaseName, context.Database.GetDbConnection().Database);
        Assert.EndsWith("_InitialCreate", Assert.Single(await context.Database.GetAppliedMigrationsAsync()));
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task WorkflowJobsAndBothDependencyNavigationsSurviveReloading()
    {
        await using FlowForgeDbContext context = CreateContext();
        WorkflowDefinition workflow = new() { Name = "Report" };
        JobDefinition first = new() { WorkflowDefinitionId = workflow.Id, Key = "collect", Name = "Collect", JobType = "Read", WorkflowDefinition = workflow };
        JobDefinition second = new() { WorkflowDefinitionId = workflow.Id, Key = "export", Name = "Export", JobType = "Write", WorkflowDefinition = workflow, Configuration = "{}" };
        JobDependency dependency = new() { WorkflowDefinitionId = workflow.Id, JobDefinition = second, DependsOnJobDefinition = first };
        context.JobDependencies.Add(dependency);
        await context.SaveChangesAsync();

        Assert.True(dependency.Id > 0);
        await using FlowForgeDbContext reader = CreateContext();
        WorkflowDefinition stored = await reader.WorkflowDefinitions.Include(x => x.JobDefinitions).ThenInclude(x => x.Dependencies).SingleAsync();
        Assert.Equal(workflow.Id, stored.Id);
        Assert.True(stored.Active);
        Assert.Equal(2, stored.JobDefinitions.Count);
        JobDefinition dependent = Assert.Single(stored.JobDefinitions, x => x.Key == "export");
        Assert.Equal("{}", dependent.Configuration);
        JobDependency link = Assert.Single(dependent.Dependencies);
        Assert.Equal(workflow.Id, link.WorkflowDefinitionId);
        Assert.Equal(first.Id, link.DependsOnJobDefinition.Id);
        Assert.Same(link, Assert.Single(link.DependsOnJobDefinition.Dependents));
        Assert.Same(dependent, link.JobDefinition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task JobKeysAreUniqueOnlyWithinTheirWorkflow(bool sameWorkflow)
    {
        await using FlowForgeDbContext context = CreateContext();
        WorkflowDefinition first = new() { Name = "First" };
        WorkflowDefinition second = sameWorkflow ? first : new WorkflowDefinition { Name = "Second" };
        context.JobDefinitions.Add(new JobDefinition { WorkflowDefinitionId = first.Id, WorkflowDefinition = first, Key = "collect", Name = "Collect", JobType = "Read" });
        context.JobDefinitions.Add(new JobDefinition { WorkflowDefinitionId = second.Id, WorkflowDefinition = second, Key = "collect", Name = "Collect", JobType = "Read" });

        if (sameWorkflow)
        {
            await AssertSqlFailure(context, 2601, "IX_JobDefinitions_WorkflowDefinitionId_Key");
            return;
        }

        await context.SaveChangesAsync();
        Assert.Equal(2, await context.JobDefinitions.CountAsync(x => x.Key == "collect"));
        Assert.Equal(2, await context.JobDefinitions.Select(x => x.WorkflowDefinitionId).Distinct().CountAsync());
    }

    [Fact]
    public async Task AJobCannotReferenceAMissingWorkflow()
    {
        await using FlowForgeDbContext context = CreateContext();
        context.JobDefinitions.Add(new JobDefinition { WorkflowDefinitionId = Guid.NewGuid().ToString(), Key = "collect", Name = "Collect", JobType = "Read" });

        await AssertSqlFailure(context, 547, "FK_JobDefinitions_WorkflowDefinitions_WorkflowDefinitionId");
    }

    [Theory]
    [InlineData("duplicate", 2601, "IX_JobDependencies_JobDefinitionId_DependsOnJobDefinitionId")]
    [InlineData("self", 547, "CK_JobDependencies_NoSelfDependency")]
    [InlineData("cross-workflow-dependent", 547, "FK_JobDependencies_JobDefinitions_WorkflowDefinitionId_JobDefinitionId")]
    [InlineData("cross-workflow-prerequisite", 547, "FK_JobDependencies_JobDefinitions_WorkflowDefinitionId_DependsOnJobDefinitionId")]
    [InlineData("missing-dependent", 547, "FK_JobDependencies_JobDefinitions_WorkflowDefinitionId_JobDefinitionId")]
    [InlineData("missing-prerequisite", 547, "FK_JobDependencies_JobDefinitions_WorkflowDefinitionId_DependsOnJobDefinitionId")]
    public async Task SqlServerRejectsInvalidDependencies(string scenario, int number, string constraint)
    {
        await using FlowForgeDbContext context = CreateContext();
        (WorkflowDefinition workflow, JobDefinition first, JobDefinition second, JobDefinition outside) = await SaveJobs(context);
        JobDependency dependency = new() { WorkflowDefinitionId = workflow.Id, JobDefinitionId = second.Id, DependsOnJobDefinitionId = first.Id };

        switch (scenario)
        {
            case "duplicate":
                context.JobDependencies.Add(new JobDependency { WorkflowDefinitionId = workflow.Id, JobDefinitionId = second.Id, DependsOnJobDefinitionId = first.Id });
                await context.SaveChangesAsync();
                break;
            case "self":
                dependency.DependsOnJobDefinitionId = second.Id;
                break;
            case "cross-workflow-dependent":
                dependency.JobDefinitionId = outside.Id;
                break;
            case "cross-workflow-prerequisite":
                dependency.DependsOnJobDefinitionId = outside.Id;
                break;
            case "missing-dependent":
                dependency.JobDefinitionId = Guid.NewGuid().ToString();
                break;
            case "missing-prerequisite":
                dependency.DependsOnJobDefinitionId = Guid.NewGuid().ToString();
                break;
        }

        context.ChangeTracker.Clear();
        context.JobDependencies.Add(dependency);
        await AssertSqlFailure(context, number, constraint);
    }

    [Theory]
    [InlineData("workflow", "FK_JobDefinitions_WorkflowDefinitions_WorkflowDefinitionId")]
    [InlineData("dependent", "FK_JobDependencies_JobDefinitions_WorkflowDefinitionId_JobDefinitionId")]
    [InlineData("prerequisite", "FK_JobDependencies_JobDefinitions_WorkflowDefinitionId_DependsOnJobDefinitionId")]
    public async Task ReferencedRecordsCannotBeDeleted(string record, string constraint)
    {
        await using FlowForgeDbContext context = CreateContext();
        (WorkflowDefinition workflow, JobDefinition first, JobDefinition second, _) = await SaveJobs(context);
        context.JobDependencies.Add(new JobDependency { WorkflowDefinitionId = workflow.Id, JobDefinitionId = second.Id, DependsOnJobDefinitionId = first.Id });
        await context.SaveChangesAsync();

        context.ChangeTracker.Clear();
        if (record == "workflow")
        {
            context.WorkflowDefinitions.Remove(new WorkflowDefinition { Id = workflow.Id });
        }
        else
        {
            context.JobDefinitions.Remove(new JobDefinition { Id = record == "dependent" ? second.Id : first.Id, WorkflowDefinitionId = workflow.Id });
        }

        await AssertSqlFailure(context, 547, constraint);
    }

    private static async Task<(WorkflowDefinition Workflow, JobDefinition First, JobDefinition Second, JobDefinition Outside)> SaveJobs(FlowForgeDbContext context)
    {
        WorkflowDefinition workflow = new() { Name = "Report" };
        WorkflowDefinition other = new() { Name = "Other" };
        JobDefinition first = new() { WorkflowDefinitionId = workflow.Id, Key = "collect", Name = "Collect", JobType = "Read" };
        JobDefinition second = new() { WorkflowDefinitionId = workflow.Id, Key = "export", Name = "Export", JobType = "Write" };
        JobDefinition outside = new() { WorkflowDefinitionId = other.Id, Key = "collect", Name = "Collect", JobType = "Read" };

        context.WorkflowDefinitions.AddRange(workflow, other);
        context.JobDefinitions.AddRange(first, second, outside);
        await context.SaveChangesAsync();

        return (workflow, first, second, outside);
    }

    private static async Task AssertSqlFailure(FlowForgeDbContext context, int number, string constraint)
    {
        DbUpdateException error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        SqlException sqlError = Assert.IsType<SqlException>(error.GetBaseException());
        Assert.Equal(number, sqlError.Number);
        Assert.Contains(constraint, sqlError.Message);
    }
}
