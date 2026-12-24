using Notifier.Core.Logic;

namespace Notifier.Core.Tests;

public class PollingLoopTests
{
    private static readonly TimeSpan Safety = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task FirstCheck_RunsImmediately_AndCheckNowSkipsWaiting()
    {
        using var cts = new CancellationTokenSource();
        using var checks = new SemaphoreSlim(0);
        var loop = new PollingLoop(
            _ =>
            {
                checks.Release();
                return Task.FromResult(true);
            },
            _ => Timeout.InfiniteTimeSpan,
            _ => { });

        var run = loop.RunAsync(cts.Token);

        Assert.True(await checks.WaitAsync(Safety));

        loop.CheckNow();
        Assert.True(await checks.WaitAsync(Safety));

        cts.Cancel();
        await run.WaitAsync(Safety);
    }

    [Fact]
    public async Task CheckNow_DuringCheck_RunsOneMoreCheck()
    {
        using var cts = new CancellationTokenSource();
        var firstCheckMayFinish = new TaskCompletionSource<bool>();
        var secondCheckStarted = new TaskCompletionSource();
        var checks = 0;
        var loop = new PollingLoop(
            _ =>
            {
                checks++;
                if (checks == 1)
                    return firstCheckMayFinish.Task;

                secondCheckStarted.TrySetResult();
                return Task.FromResult(true);
            },
            _ => Timeout.InfiniteTimeSpan,
            _ => { });

        var run = loop.RunAsync(cts.Token);
        loop.CheckNow();
        loop.CheckNow();
        Assert.Equal(1, checks);

        firstCheckMayFinish.SetResult(true);
        await secondCheckStarted.Task.WaitAsync(Safety);

        cts.Cancel();
        await run.WaitAsync(Safety);
        Assert.Equal(2, checks);
    }

    [Fact]
    public async Task Failures_AreCounted_AndSuccessResetsThem()
    {
        using var cts = new CancellationTokenSource();
        var outcomes = new Queue<bool>(new[] { false, false, true, false });
        var failures = new List<int>();
        var loop = new PollingLoop(
            _ => Task.FromResult(outcomes.Dequeue()),
            count =>
            {
                failures.Add(count);
                if (outcomes.Count == 0)
                    cts.Cancel();
                return TimeSpan.Zero;
            },
            _ => { });

        await loop.RunAsync(cts.Token).WaitAsync(Safety);

        Assert.Equal(new[] { 1, 2, 0, 1 }, failures);
    }

    [Fact]
    public async Task UnexpectedException_IsReported_AndDoesNotStopLoop()
    {
        using var cts = new CancellationTokenSource();
        var errors = new List<string>();
        var checks = 0;
        var loop = new PollingLoop(
            _ =>
            {
                if (++checks == 1)
                    throw new InvalidOperationException("neočekivano");

                cts.Cancel();
                return Task.FromResult(true);
            },
            _ => TimeSpan.Zero,
            ex => errors.Add(ex.Message));

        await loop.RunAsync(cts.Token).WaitAsync(Safety);

        Assert.Equal(new[] { "neočekivano" }, errors);
        Assert.Equal(2, checks);
    }

    [Theory]
    [InlineData(60, 0, 0.5, 60)]
    [InlineData(60, 0, 0.0, 54)]
    [InlineData(60, 0, 1.0, 66)]
    [InlineData(60, 1, 0.5, 120)]
    [InlineData(60, 2, 0.5, 240)]
    [InlineData(60, 3, 0.5, 480)]
    [InlineData(60, 50, 0.5, 480)]
    [InlineData(5, 0, 0.0, 5)]
    [InlineData(86400, 3, 1.0, 86400)]
    public void Delay_GrowsWithFailures_AndStaysWithinLimits(
        int interval, int failures, double random, int expectedSeconds)
    {
        var delay = PollingDelay.Compute(interval, failures, random);

        Assert.Equal(expectedSeconds, (int)Math.Round(delay.TotalSeconds));
    }
}
