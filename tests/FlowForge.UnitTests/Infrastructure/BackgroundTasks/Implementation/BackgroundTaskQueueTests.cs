using FlowForge.Infrastructure.BackgroundTasks.Implementation;
using FlowForge.Infrastructure.BackgroundTasks.Interfaces;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Xunit;

namespace FlowForge.UnitTests.Infrastructure.BackgroundTasks.Implementation;

public class BackgroundTaskQueueTests
{
    private readonly RecordingJobClient _client = new();
    private readonly IBackgroundTaskQueue _queue;

    public BackgroundTaskQueueTests()
    {
        _queue = new BackgroundTaskQueue(_client);
    }

    [Fact]
    public void EnqueueCreatesOneJobForTheRequestedTaskAndReturnsItsId()
    {
        TestRequest request = new("report");

        string jobId = _queue.Enqueue<TestTask, TestRequest>(request);

        Assert.Equal("job-1", jobId);
        (Job job, IState state) = Assert.Single(_client.Jobs);
        Assert.IsType<EnqueuedState>(state);
        Assert.Equal(typeof(TestTask), job.Type);
        Assert.Equal(nameof(TestTask.ExecuteAsync), job.Method.Name);
        Assert.Same(request, Assert.Single(job.Args));
    }

    [Fact]
    public void EnqueueRangePreservesRequestAndJobIdOrder()
    {
        TestRequest first = new("first");
        TestRequest second = new("second");

        IReadOnlyCollection<string> ids = _queue.EnqueueRange<TestTask, TestRequest>([first, second]);

        Assert.Equal(["job-1", "job-2"], ids);
        Assert.Collection(_client.Jobs, item => Assert.Same(first, Assert.Single(item.Job.Args)), item => Assert.Same(second, Assert.Single(item.Job.Args)));
    }

    [Fact]
    public void EmptyRangeCreatesNoJobs()
    {
        Assert.Empty(_queue.EnqueueRange<TestTask, TestRequest>([]));
        Assert.Empty(_client.Jobs);
    }

    [Fact]
    public void EnqueueRangeStopsAtTheFirstFailureWithoutResubmittingEarlierJobs()
    {
        _client.FailOnCall = 2;
        TestRequest first = new("first");

        Assert.Throws<InvalidOperationException>(() => _queue.EnqueueRange<TestTask, TestRequest>([first, new("second"), new("third")]));

        Assert.Equal(2, _client.Calls);
        Assert.Same(first, Assert.Single(Assert.Single(_client.Jobs).Job.Args));
    }

    public sealed record TestRequest(string Value);

    public sealed class TestTask : IBackgroundTask<TestRequest>
    {
        public Task ExecuteAsync(TestRequest request)
        {
            throw new InvalidOperationException("Enqueue must not execute the task.");
        }
    }

    private sealed class RecordingJobClient : IBackgroundJobClient
    {
        public List<(Job Job, IState State)> Jobs { get; } = [];
        public int Calls { get; private set; }
        public int? FailOnCall { get; set; }

        public string Create(Job job, IState state)
        {
            Calls++;
            if (Calls == FailOnCall)
            {
                throw new InvalidOperationException("Job creation failed.");
            }

            Jobs.Add((job, state));
            return $"job-{Calls}";
        }

        public bool ChangeState(string jobId, IState state, string? expectedState)
        {
            throw new NotSupportedException();
        }
    }
}
