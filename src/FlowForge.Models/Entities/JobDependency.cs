namespace FlowForge.Models.Entities;

// Defines a prerequisite relationship between two jobs,
// where one job must complete successfully before
// the other job can execute.
public class JobDependency
{
    public long Id { get; set; }
    public string WorkflowDefinitionId { get; set; } = string.Empty;
    public string JobDefinitionId { get; set; } = string.Empty;
    public string DependsOnJobDefinitionId { get; set; } = string.Empty;
    public JobDefinition JobDefinition { get; set; } = null!;
    public JobDefinition DependsOnJobDefinition { get; set; } = null!;
}