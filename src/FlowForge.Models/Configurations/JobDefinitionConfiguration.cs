using FlowForge.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FlowForge.Models.Configurations;

public class JobDefinitionConfiguration : IEntityTypeConfiguration<JobDefinition>
{
    public void Configure(EntityTypeBuilder<JobDefinition> builder)
    {
        builder.ToTable("JobDefinitions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasMaxLength(36)
            .IsUnicode(false)
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(x => x.WorkflowDefinitionId)
            .HasMaxLength(36)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(x => x.Key)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(1000);

        builder.Property(x => x.JobType)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.Configuration)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired(false);

        builder.HasAlternateKey(x => new
        {
            x.WorkflowDefinitionId,
            x.Id
        });

        builder.HasIndex(x => new
        {
            x.WorkflowDefinitionId,
            x.Key
        }).IsUnique();

        builder.HasOne(x => x.WorkflowDefinition)
            .WithMany(x => x.JobDefinitions)
            .HasForeignKey(x => x.WorkflowDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}