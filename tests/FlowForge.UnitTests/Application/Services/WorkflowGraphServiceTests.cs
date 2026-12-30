using FlowForge.Application.Interfaces;
using FlowForge.Application.Services;
using FlowForge.Models.Entities;
using Xunit;

namespace FlowForge.UnitTests.Application.Services;

public class WorkflowGraphServiceTests
{
    private readonly IWorkflowGraphService _service = new WorkflowGraphService();

    [Fact]
    public void EmptyGraphHasNoCircularDependency()
    {
        Assert.False(_service.HasCircularDependency([], []));
    }

    [Fact]
    public void SingleJobWithoutDependenciesHasNoCircularDependency()
    {
        JobDefinition job = new();

        Assert.False(_service.HasCircularDependency([job], []));
    }

    [Fact]
    public void IndependentJobsHaveNoCircularDependency()
    {
        JobDefinition first = new();
        JobDefinition second = new();
        JobDefinition third = new();

        Assert.False(_service.HasCircularDependency([first, second, third], []));
    }

    [Fact]
    public void LinearChainHasNoCircularDependencyRegardlessOfInputOrder()
    {
        JobDefinition first = new();
        JobDefinition second = new();
        JobDefinition third = new();
        JobDependency[] dependencies = [DependsOn(third, second), DependsOn(second, first)];

        Assert.False(_service.HasCircularDependency([third, first, second], dependencies));
    }

    [Fact]
    public void ParallelJobsCanShareTheSamePrerequisite()
    {
        JobDefinition prerequisite = new();
        JobDefinition first = new();
        JobDefinition second = new();
        JobDependency[] dependencies = [DependsOn(first, prerequisite), DependsOn(second, prerequisite)];

        Assert.False(_service.HasCircularDependency([first, second, prerequisite], dependencies));
    }

    [Fact]
    public void AJobCanDependOnMultipleIndependentPrerequisites()
    {
        JobDefinition first = new();
        JobDefinition second = new();
        JobDefinition dependent = new();
        JobDependency[] dependencies = [DependsOn(dependent, first), DependsOn(dependent, second)];

        Assert.False(_service.HasCircularDependency([dependent, first, second], dependencies));
    }

    [Fact]
    public void ParallelBranchesCanRejoinWithoutCreatingACycle()
    {
        JobDefinition start = new();
        JobDefinition left = new();
        JobDefinition right = new();
        JobDefinition finish = new();
        JobDependency[] dependencies = [DependsOn(left, start), DependsOn(right, start), DependsOn(finish, left), DependsOn(finish, right)];

        Assert.False(_service.HasCircularDependency([finish, left, right, start], dependencies));
    }

    [Fact]
    public void DisconnectedChainsAndAnIsolatedJobHaveNoCircularDependency()
    {
        JobDefinition first = new();
        JobDefinition second = new();
        JobDefinition third = new();
        JobDefinition fourth = new();
        JobDefinition isolated = new();
        JobDependency[] dependencies = [DependsOn(second, first), DependsOn(fourth, third)];

        Assert.False(_service.HasCircularDependency([first, second, third, fourth, isolated], dependencies));
    }

    [Fact]
    public void AJobDependingOnItselfIsCircular()
    {
        JobDefinition job = new();

        Assert.True(_service.HasCircularDependency([job], [DependsOn(job, job)]));
    }

    [Fact]
    public void TwoJobsDependingOnEachOtherAreCircular()
    {
        JobDefinition first = new();
        JobDefinition second = new();

        Assert.True(_service.HasCircularDependency([first, second], [DependsOn(first, second), DependsOn(second, first)]));
    }

    [Fact]
    public void ThreeJobsFormACycleWhenTheFirstDependsOnTheLast()
    {
        JobDefinition first = new();
        JobDefinition second = new();
        JobDefinition third = new();
        JobDependency[] dependencies = [DependsOn(second, first), DependsOn(third, second), DependsOn(first, third)];

        Assert.True(_service.HasCircularDependency([first, second, third], dependencies));
    }

    [Fact]
    public void AReadyPrerequisiteDoesNotHideACycleWithinALargerWorkflow()
    {
        JobDefinition start = new();
        JobDefinition first = new();
        JobDefinition second = new();
        JobDefinition third = new();
        JobDefinition finish = new();
        JobDependency[] dependencies = [DependsOn(first, start), DependsOn(second, first), DependsOn(third, second), DependsOn(first, third), DependsOn(finish, third)];

        Assert.True(_service.HasCircularDependency([start, first, second, third, finish], dependencies));
    }

    [Fact]
    public void ADisconnectedCycleIsDetectedEvenWhenTheOtherChainCanFinish()
    {
        JobDefinition first = new();
        JobDefinition second = new();
        JobDefinition third = new();
        JobDefinition fourth = new();
        JobDefinition isolated = new();
        JobDependency[] dependencies = [DependsOn(second, first), DependsOn(third, fourth), DependsOn(fourth, third)];

        Assert.True(_service.HasCircularDependency([first, second, third, fourth, isolated], dependencies));
    }

    [Fact]
    public void NullJobCollectionIsRejected()
    {
        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() => _service.HasCircularDependency(null!, []));

        Assert.Equal("jobDefinitions", error.ParamName);
    }

    [Fact]
    public void NullDependencyCollectionIsRejected()
    {
        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() => _service.HasCircularDependency([], null!));

        Assert.Equal("jobDependencies", error.ParamName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidationPreservesTheSuppliedEntitiesAndCollections(bool circular)
    {
        string workflowId = Guid.NewGuid().ToString();
        JobDefinition first = new() { WorkflowDefinitionId = workflowId, Key = "collect", Name = "Collect", JobType = "Read" };
        JobDefinition second = new() { WorkflowDefinitionId = workflowId, Key = "export", Name = "Export", JobType = "Write" };
        string firstId = first.Id;
        string secondId = second.Id;
        JobDependency forward = DependsOn(second, first);
        forward.Id = 1;
        forward.WorkflowDefinitionId = workflowId;
        forward.JobDefinition = second;
        forward.DependsOnJobDefinition = first;
        second.Dependencies.Add(forward);
        first.Dependents.Add(forward);
        JobDependency reverse = DependsOn(first, second);
        List<JobDefinition> jobs = [second, first];
        List<JobDependency> dependencies = circular ? [forward, reverse] : [forward];

        Assert.Equal(circular, _service.HasCircularDependency(jobs, dependencies));

        Assert.Equal([second, first], jobs);
        Assert.Equal(circular ? 2 : 1, dependencies.Count);
        Assert.Same(forward, dependencies[0]);
        Assert.Equal(firstId, first.Id);
        Assert.Equal(secondId, second.Id);
        Assert.Equal(workflowId, first.WorkflowDefinitionId);
        Assert.Equal(workflowId, second.WorkflowDefinitionId);
        Assert.Equal("collect", first.Key);
        Assert.Equal("export", second.Key);
        Assert.Equal("Collect", first.Name);
        Assert.Equal("Export", second.Name);
        Assert.Equal("Read", first.JobType);
        Assert.Equal("Write", second.JobType);
        Assert.Equal(1, forward.Id);
        Assert.Equal(workflowId, forward.WorkflowDefinitionId);
        Assert.Equal(secondId, forward.JobDefinitionId);
        Assert.Equal(firstId, forward.DependsOnJobDefinitionId);
        Assert.Same(second, forward.JobDefinition);
        Assert.Same(first, forward.DependsOnJobDefinition);
        Assert.Same(forward, Assert.Single(second.Dependencies));
        Assert.Same(forward, Assert.Single(first.Dependents));
        Assert.Empty(first.Dependencies);
        Assert.Empty(second.Dependents);
        if (circular)
        {
            Assert.Same(reverse, dependencies[1]);
            Assert.Equal(firstId, reverse.JobDefinitionId);
            Assert.Equal(secondId, reverse.DependsOnJobDefinitionId);
        }
    }

    [Fact]
    public void RepeatedCallsDoNotRetainDependenciesOrProcessedJobs()
    {
        JobDefinition first = new();
        JobDefinition second = new();
        JobDefinition[] jobs = [first, second];
        JobDependency forward = DependsOn(second, first);
        JobDependency reverse = DependsOn(first, second);

        Assert.True(_service.HasCircularDependency(jobs, [forward, reverse]));
        Assert.False(_service.HasCircularDependency(jobs, [forward]));
        Assert.False(_service.HasCircularDependency([], []));
        Assert.True(_service.HasCircularDependency(jobs, [forward, reverse]));
        Assert.False(_service.HasCircularDependency(jobs, []));
    }

    private static JobDependency DependsOn(JobDefinition job, JobDefinition prerequisite)
    {
        return new JobDependency { JobDefinitionId = job.Id, DependsOnJobDefinitionId = prerequisite.Id };
    }
}
