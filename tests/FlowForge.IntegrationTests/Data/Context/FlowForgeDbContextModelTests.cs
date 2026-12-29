using FlowForge.Data.Context;
using FlowForge.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace FlowForge.IntegrationTests.Data.Context;

public class FlowForgeDbContextModelTests : IDisposable
{
    private readonly FlowForgeDbContext _context = new(new DbContextOptionsBuilder<FlowForgeDbContext>().UseSqlServer("Server=localhost;Database=FlowForgeModelTest;Integrated Security=true").Options);

    [Fact]
    public void TheModelsAssemblySuppliesOnlyTheThreeWorkflowTables()
    {
        IModel model = _context.GetService<IDesignTimeModel>().Model;

        Assert.Equal(3, model.GetEntityTypes().Count());
        Assert.Equal("WorkflowDefinitions", model.FindEntityType(typeof(WorkflowDefinition))!.GetTableName());
        Assert.Equal("JobDefinitions", model.FindEntityType(typeof(JobDefinition))!.GetTableName());
        Assert.Equal("JobDependencies", model.FindEntityType(typeof(JobDependency))!.GetTableName());
        Assert.False(_context.Database.HasPendingModelChanges());
        Assert.EndsWith("_InitialCreate", Assert.Single(_context.Database.GetMigrations()));
    }

    [Fact]
    public void WorkflowColumnsPreserveLengthsNullabilityAndActiveDefault()
    {
        IEntityType workflow = _context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(WorkflowDefinition))!;

        Assert.Equal(6, workflow.GetProperties().Count());
        AssertColumn(workflow, nameof(WorkflowDefinition.Id), "varchar(36)", false, 36, false);
        AssertColumn(workflow, nameof(WorkflowDefinition.Name), "nvarchar(200)", false, 200, true);
        AssertColumn(workflow, nameof(WorkflowDefinition.Description), "nvarchar(1000)", true, 1000, true);
        AssertColumn(workflow, nameof(WorkflowDefinition.Active), "bit", false);
        AssertColumn(workflow, nameof(WorkflowDefinition.CreatedAt), "datetimeoffset", false);
        AssertColumn(workflow, nameof(WorkflowDefinition.UpdatedAt), "datetimeoffset", true);
        Assert.Equal(true, workflow.FindProperty(nameof(WorkflowDefinition.Active))!.GetDefaultValue());
        Assert.Equal(ValueGenerated.Never, workflow.FindProperty(nameof(WorkflowDefinition.Id))!.ValueGenerated);
    }

    [Fact]
    public void JobColumnsAndKeysMatchTheWorkflowModel()
    {
        IEntityType job = _context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(JobDefinition))!;

        Assert.Equal(9, job.GetProperties().Count());
        AssertColumn(job, nameof(JobDefinition.Id), "varchar(36)", false, 36, false);
        AssertColumn(job, nameof(JobDefinition.WorkflowDefinitionId), "varchar(36)", false, 36, false);
        AssertColumn(job, nameof(JobDefinition.Key), "nvarchar(128)", false, 128, true);
        AssertColumn(job, nameof(JobDefinition.Name), "nvarchar(200)", false, 200, true);
        AssertColumn(job, nameof(JobDefinition.Description), "nvarchar(1000)", true, 1000, true);
        AssertColumn(job, nameof(JobDefinition.JobType), "nvarchar(128)", false, 128, true);
        AssertColumn(job, nameof(JobDefinition.Configuration), "nvarchar(max)", true, null, true);
        AssertColumn(job, nameof(JobDefinition.CreatedAt), "datetimeoffset", false);
        AssertColumn(job, nameof(JobDefinition.UpdatedAt), "datetimeoffset", true);
        Assert.Equal(ValueGenerated.Never, job.FindProperty(nameof(JobDefinition.Id))!.ValueGenerated);

        IKey alternate = Assert.Single(job.GetKeys(), x => !x.IsPrimaryKey());
        Assert.Equal(["WorkflowDefinitionId", "Id"], alternate.Properties.Select(x => x.Name));
        IIndex index = Assert.Single(job.GetIndexes());
        Assert.True(index.IsUnique);
        Assert.Equal(["WorkflowDefinitionId", "Key"], index.Properties.Select(x => x.Name));
    }

    [Fact]
    public void DependencyUsesAnIdentityAndRequiredNonUnicodeReferences()
    {
        IEntityType dependency = _context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(JobDependency))!;

        Assert.Equal(4, dependency.GetProperties().Count());
        AssertColumn(dependency, nameof(JobDependency.Id), "bigint", false);
        Assert.Equal(SqlServerValueGenerationStrategy.IdentityColumn, SqlServerPropertyExtensions.GetValueGenerationStrategy(dependency.FindProperty(nameof(JobDependency.Id))!));
        AssertColumn(dependency, nameof(JobDependency.WorkflowDefinitionId), "varchar(36)", false, 36, false);
        AssertColumn(dependency, nameof(JobDependency.JobDefinitionId), "varchar(36)", false, 36, false);
        AssertColumn(dependency, nameof(JobDependency.DependsOnJobDefinitionId), "varchar(36)", false, 36, false);
    }

    [Fact]
    public void EveryTableHasItsOwnIdPrimaryKey()
    {
        IModel model = _context.GetService<IDesignTimeModel>().Model;

        foreach (IEntityType entity in model.GetEntityTypes())
        {
            Assert.Equal("Id", Assert.Single(entity.FindPrimaryKey()!.Properties).Name);
        }
    }

    [Fact]
    public void BothDependencyReferencesUseTheSameWorkflowAndJobAlternateKey()
    {
        IModel model = _context.GetService<IDesignTimeModel>().Model;
        IEntityType job = model.FindEntityType(typeof(JobDefinition))!;
        IEntityType dependency = model.FindEntityType(typeof(JobDependency))!;
        IForeignKey workflow = Assert.Single(job.GetForeignKeys());

        Assert.Equal(typeof(WorkflowDefinition), workflow.PrincipalEntityType.ClrType);
        Assert.Equal("WorkflowDefinitionId", Assert.Single(workflow.Properties).Name);
        Assert.Equal("Id", Assert.Single(workflow.PrincipalKey.Properties).Name);
        Assert.Equal("WorkflowDefinition", workflow.DependentToPrincipal!.Name);
        Assert.Equal("JobDefinitions", workflow.PrincipalToDependent!.Name);
        Assert.Equal(DeleteBehavior.Restrict, workflow.DeleteBehavior);
        Assert.True(workflow.IsRequired);

        IKey alternate = Assert.Single(job.GetKeys(), x => !x.IsPrimaryKey());
        Assert.Equal(2, dependency.GetForeignKeys().Count());
        IForeignKey dependent = Assert.Single(dependency.GetForeignKeys(), x => x.DependentToPrincipal!.Name == "JobDefinition");
        IForeignKey prerequisite = Assert.Single(dependency.GetForeignKeys(), x => x.DependentToPrincipal!.Name == "DependsOnJobDefinition");
        Assert.Equal(["WorkflowDefinitionId", "JobDefinitionId"], dependent.Properties.Select(x => x.Name));
        Assert.Equal(["WorkflowDefinitionId", "DependsOnJobDefinitionId"], prerequisite.Properties.Select(x => x.Name));
        Assert.Equal("Dependencies", dependent.PrincipalToDependent!.Name);
        Assert.Equal("Dependents", prerequisite.PrincipalToDependent!.Name);

        foreach (IForeignKey reference in dependency.GetForeignKeys())
        {
            Assert.Same(alternate, reference.PrincipalKey);
            Assert.Equal(DeleteBehavior.Restrict, reference.DeleteBehavior);
            Assert.True(reference.IsRequired);
            Assert.False(reference.IsUnique);
        }
    }

    [Fact]
    public void DependencyIndexesAndSelfDependencyCheckMatchTheMigration()
    {
        IEntityType dependency = _context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(JobDependency))!;
        ICheckConstraint check = Assert.Single(dependency.GetCheckConstraints());
        Assert.Equal("CK_JobDependencies_NoSelfDependency", check.Name);
        Assert.Equal("[JobDefinitionId] <> [DependsOnJobDefinitionId]", check.Sql);

        IIndex unique = Assert.Single(dependency.GetIndexes(), x => x.IsUnique);
        Assert.Equal(["JobDefinitionId", "DependsOnJobDefinitionId"], unique.Properties.Select(x => x.Name));
        Assert.Equal(4, dependency.GetIndexes().Count());
        Assert.Contains(dependency.GetIndexes(), x => x.Properties.Select(p => p.Name).SequenceEqual(["DependsOnJobDefinitionId"]));
        Assert.Contains(dependency.GetIndexes(), x => x.Properties.Select(p => p.Name).SequenceEqual(["WorkflowDefinitionId", "JobDefinitionId"]));
        Assert.Contains(dependency.GetIndexes(), x => x.Properties.Select(p => p.Name).SequenceEqual(["WorkflowDefinitionId", "DependsOnJobDefinitionId"]));
    }

    private static void AssertColumn(IEntityType entity, string name, string type, bool nullable, int? length = null, bool? unicode = null)
    {
        IProperty property = entity.FindProperty(name)!;
        Assert.Equal(type, property.GetColumnType());
        Assert.Equal(nullable, property.IsNullable);
        Assert.Equal(length, property.GetMaxLength());
        if (unicode.HasValue)
        {
            Assert.Equal(unicode.Value, property.GetRelationalTypeMapping().IsUnicode);
        }
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
