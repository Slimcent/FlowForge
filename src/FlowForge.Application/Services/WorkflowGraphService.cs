using FlowForge.Application.Interfaces;
using FlowForge.Models.Entities;

namespace FlowForge.Application.Services;

public class WorkflowGraphService : IWorkflowGraphService
{
    public bool HasCircularDependency(IReadOnlyCollection<JobDefinition> jobDefinitions, IReadOnlyCollection<JobDependency> jobDependencies)
    {
        ArgumentNullException.ThrowIfNull(jobDefinitions);
        ArgumentNullException.ThrowIfNull(jobDependencies);

        Dictionary<string, int> dependencyCounts = new();
        Dictionary<string, List<string>> dependentJobs = new();

        foreach (JobDefinition jobDefinition in jobDefinitions)
        {
            dependencyCounts.Add(jobDefinition.Id, 0);
            dependentJobs.Add(jobDefinition.Id, new List<string>());
        }

        foreach (JobDependency jobDependency in jobDependencies)
        {
            dependencyCounts[jobDependency.JobDefinitionId]++;
            dependentJobs[jobDependency.DependsOnJobDefinitionId].Add(jobDependency.JobDefinitionId);
        }

        Queue<string> readyJobs = new();

        foreach (KeyValuePair<string, int> dependencyCount in dependencyCounts)
        {
            if (dependencyCount.Value == 0)
            {
                readyJobs.Enqueue(dependencyCount.Key);
            }
        }

        int processedJobs = 0;

        while (readyJobs.Count > 0)
        {
            string jobId = readyJobs.Dequeue();
            processedJobs++;

            foreach (string dependentJobId in dependentJobs[jobId])
            {
                dependencyCounts[dependentJobId]--;

                if (dependencyCounts[dependentJobId] == 0)
                {
                    readyJobs.Enqueue(dependentJobId);
                }
            }
        }

        return processedJobs != jobDefinitions.Count;
    }
}