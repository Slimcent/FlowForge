namespace FlowForge.Models.Entities;

// A JobDefinition describes a single unit of work that can be performed as part of a workflow.

// A WorkflowDefinition represents a specific process or objective that FlowForge is configured to accomplish
// Eg Document Processing, Financial Report Generation, Image Processing.



public class JobDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string WorkflowDefinitionId { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string JobType { get; set; } = string.Empty;
    public string? Configuration { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public WorkflowDefinition WorkflowDefinition { get; set; } = null!;
    public ICollection<JobDependency> Dependencies { get; set; } = [];
    public ICollection<JobDependency> Dependents { get; set; } = [];
}