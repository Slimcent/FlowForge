using FlowForge.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FlowForge.Models.Configurations;

public class JobDependencyConfiguration : IEntityTypeConfiguration<JobDependency>
{
    public void Configure(EntityTypeBuilder<JobDependency> builder)
    {
        builder.ToTable("JobDependencies", table =>
        {
            table.HasCheckConstraint("CK_JobDependencies_NoSelfDependency", "[JobDefinitionId] <> [DependsOnJobDefinitionId]");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedOnAdd();

        builder.Property(x => x.WorkflowDefinitionId)
            .HasMaxLength(36)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(x => x.JobDefinitionId)
            .HasMaxLength(36)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(x => x.DependsOnJobDefinitionId)
            .HasMaxLength(36)
            .IsUnicode(false)
            .IsRequired();

        builder.HasIndex(x => new
        {
            x.JobDefinitionId,
            x.DependsOnJobDefinitionId
        }).IsUnique();

        builder.HasIndex(x => x.DependsOnJobDefinitionId);

        builder.HasOne(x => x.JobDefinition)
            .WithMany(x => x.Dependencies)
            .HasForeignKey(x => new
            {
                x.WorkflowDefinitionId,
                x.JobDefinitionId
            })
            .HasPrincipalKey(x => new
            {
                x.WorkflowDefinitionId,
                x.Id
            })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DependsOnJobDefinition)
            .WithMany(x => x.Dependents)
            .HasForeignKey(x => new
            {
                x.WorkflowDefinitionId,
                x.DependsOnJobDefinitionId
            })
            .HasPrincipalKey(x => new
            {
                x.WorkflowDefinitionId,
                x.Id
            })
            .OnDelete(DeleteBehavior.Restrict);
    }
}