namespace FlowForge.Models.Entities;

// A workflow is a collection of jobs that work together to achieve a particular objective

public class JobDependency
{
    public long Id { get; set; }
    public string JobDefinitionId { get; set; } = string.Empty;
    public string DependsOnJobDefinitionId { get; set; } = string.Empty;
    public JobDefinition JobDefinition { get; set; } = null!;
    public JobDefinition DependsOnJobDefinition { get; set; } = null!;
}