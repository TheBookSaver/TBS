using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TBS.ServiceDefaults.Options;

namespace TBS.Workers.Tests;

public class PollingWorkerBaseTests
{
    private sealed class TestWorker(
        WorkerOptions options,
        Func<CancellationToken, Task> cycle,
        Func<CancellationToken, Task>? initialise = null)
        // Fully qualified: the inherited Options property would otherwise
        // shadow the static Options.Create factory.
        : PollingWorkerBase(Microsoft.Extensions.Options.Options.Create(options), NullLogger.Instance)
    {
        public int CycleCount { get; private set; }

        public int InitialiseCount { get; private set; }

        protected override async Task ExecuteCycleAsync(CancellationToken cancellationToken)
        {
            CycleCount++;
            await cycle(cancellationToken);
        }

        protected override async Task InitialiseAsync(CancellationToken cancellationToken)
        {
            InitialiseCount++;
            if (initialise is not null)
            {
                await initialise(cancellationToken);
            }
        }
    }

    private static WorkerOptions FastPoll => new() { PollIntervalSeconds = 1 };

    [Fact]
    public async Task runs_initialise_once_before_cycling()
    {
        using var cts = new CancellationTokenSource();
        var worker = new TestWorker(FastPoll, _ => { cts.Cancel(); return Task.CompletedTask; });

        await worker.StartAsync(cts.Token);
        await worker.ExecuteTask!;

        worker.InitialiseCount.ShouldBe(1);
        worker.CycleCount.ShouldBe(1);
    }

    /// <summary>
    /// A dependency that is not up yet should not kill the worker: it enters
    /// the poll loop, where backoff applies.
    /// </summary>
    [Fact]
    public async Task continues_into_the_loop_when_initialise_throws()
    {
        using var cts = new CancellationTokenSource();
        var worker = new TestWorker(
            FastPoll,
            _ => { cts.Cancel(); return Task.CompletedTask; },
            _ => throw new InvalidOperationException("index not ready"));

        await worker.StartAsync(cts.Token);
        await worker.ExecuteTask!;

        worker.CycleCount.ShouldBe(1);
    }

    /// <summary>
    /// A failing cycle must not terminate the worker. Every legacy worker got
    /// this right; it is asserted here so the shared base cannot regress it.
    /// </summary>
    [Fact]
    public async Task keeps_running_after_a_cycle_throws()
    {
        using var cts = new CancellationTokenSource();
        var calls = 0;

        var worker = new TestWorker(FastPoll, _ =>
        {
            calls++;
            if (calls == 1)
            {
                throw new InvalidOperationException("transient");
            }

            cts.Cancel();
            return Task.CompletedTask;
        });

        await worker.StartAsync(CancellationToken.None);
        await Task.Delay(TimeSpan.FromSeconds(3), CancellationToken.None);
        await worker.StopAsync(CancellationToken.None);

        calls.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task stops_promptly_when_cancelled_during_a_cycle()
    {
        using var cts = new CancellationTokenSource();

        var worker = new TestWorker(FastPoll, async ct =>
        {
            cts.Cancel();
            await Task.Delay(Timeout.Infinite, ct);
        });

        await worker.StartAsync(cts.Token);
        await worker.ExecuteTask!;

        worker.CycleCount.ShouldBe(1);
    }

    [Fact]
    public async Task honours_the_startup_delay()
    {
        using var cts = new CancellationTokenSource();
        var options = new WorkerOptions { PollIntervalSeconds = 1, StartupDelaySeconds = 2 };
        var worker = new TestWorker(options, _ => { cts.Cancel(); return Task.CompletedTask; });

        var started = DateTime.UtcNow;
        await worker.StartAsync(cts.Token);
        await worker.ExecuteTask!;

        (DateTime.UtcNow - started).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1.5));
    }

    /// <summary>
    /// Backoff is the behaviour the legacy workers lacked entirely: all six
    /// retried on a fixed interval, so an outage produced a steady stream of
    /// identical failures for its whole duration.
    /// </summary>
    public class Backoff
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

        [Fact]
        public void first_failure_waits_the_normal_interval() =>
            PollingWorkerBase.BackoffFor(1, Interval).ShouldBe(Interval);

        [Theory]
        [InlineData(2, 20)]
        [InlineData(3, 40)]
        [InlineData(4, 80)]
        [InlineData(5, 160)]
        public void doubles_per_consecutive_failure(int failures, int expectedSeconds) =>
            PollingWorkerBase.BackoffFor(failures, Interval)
                             .ShouldBe(TimeSpan.FromSeconds(expectedSeconds));

        [Fact]
        public void is_capped_at_five_minutes() =>
            PollingWorkerBase.BackoffFor(20, Interval).ShouldBe(TimeSpan.FromMinutes(5));

        /// <summary>
        /// A long outage must not overflow the multiplication and produce a
        /// negative or wrapped delay.
        /// </summary>
        [Theory]
        [InlineData(100)]
        [InlineData(int.MaxValue)]
        public void stays_capped_and_positive_for_extreme_failure_counts(int failures)
        {
            var backoff = PollingWorkerBase.BackoffFor(failures, Interval);

            backoff.ShouldBe(TimeSpan.FromMinutes(5));
            backoff.ShouldBeGreaterThan(TimeSpan.Zero);
        }

        /// <summary>
        /// A failing worker must never poll more aggressively than a healthy
        /// one, whatever the configured interval.
        /// </summary>
        [Theory]
        [InlineData(1)]
        [InlineData(30)]
        [InlineData(600)]
        public void is_never_shorter_than_the_poll_interval(int intervalSeconds)
        {
            var interval = TimeSpan.FromSeconds(intervalSeconds);

            for (var failures = 1; failures <= 10; failures++)
            {
                PollingWorkerBase.BackoffFor(failures, interval)
                                 .ShouldBeGreaterThanOrEqualTo(
                                     interval < TimeSpan.FromMinutes(5) ? interval : TimeSpan.FromMinutes(5));
            }
        }

        /// <summary>
        /// An interval already above the cap should stay at its own length
        /// rather than being shortened to the cap.
        /// </summary>
        [Fact]
        public void does_not_shorten_an_interval_longer_than_the_cap()
        {
            var interval = TimeSpan.FromMinutes(30);

            PollingWorkerBase.BackoffFor(1, interval).ShouldBe(interval);
        }
    }
}
