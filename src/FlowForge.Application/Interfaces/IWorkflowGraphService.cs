using FlowForge.Models.Entities;

namespace FlowForge.Application.Interfaces
{
    public interface IWorkflowGraphService
    {
        bool HasCircularDependency(IReadOnlyCollection<JobDefinition> jobDefinitions, IReadOnlyCollection<JobDependency> jobDependencies);
    }
}
