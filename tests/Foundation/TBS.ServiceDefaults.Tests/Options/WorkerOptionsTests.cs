using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using TBS.ServiceDefaults.Options;

namespace TBS.ServiceDefaults.Tests.Options;

/// <summary>
/// The point of these options is that a misconfiguration fails loudly at
/// startup instead of silently falling back to an inline default, which is how
/// the legacy services behaved. These tests assert that failure actually
/// happens, and happens at the right moment.
/// </summary>
public class WorkerOptionsTests
{
    private static IServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var services = new ServiceCollection();
        services.AddWorkerOptions(configuration);

        return services.BuildServiceProvider();
    }

    private static WorkerOptions Resolve(Dictionary<string, string?> settings) =>
        BuildProvider(settings).GetRequiredService<IOptions<WorkerOptions>>().Value;

    [Fact]
    public void binds_values_from_the_Worker_section()
    {
        var options = Resolve(new()
        {
            ["Worker:PollIntervalSeconds"] = "120",
            ["Worker:BatchSize"] = "50000",
            ["Worker:MaxConcurrency"] = "8",
            ["Worker:StartupDelaySeconds"] = "15",
        });

        options.PollIntervalSeconds.ShouldBe(120);
        options.BatchSize.ShouldBe(50_000);
        options.MaxConcurrency.ShouldBe(8);
        options.StartupDelaySeconds.ShouldBe(15);
    }

    [Fact]
    public void applies_defaults_when_the_section_is_absent()
    {
        var options = Resolve([]);

        options.PollIntervalSeconds.ShouldBe(60);
        options.BatchSize.ShouldBe(1_000);
        options.MaxConcurrency.ShouldBe(4);
        options.StartupDelaySeconds.ShouldBe(0);
    }

    [Fact]
    public void exposes_TimeSpan_projections_of_the_second_based_values()
    {
        var options = Resolve(new()
        {
            ["Worker:PollIntervalSeconds"] = "90",
            ["Worker:StartupDelaySeconds"] = "5",
        });

        options.PollInterval.ShouldBe(TimeSpan.FromSeconds(90));
        options.StartupDelay.ShouldBe(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData("Worker:PollIntervalSeconds", "0")]
    [InlineData("Worker:PollIntervalSeconds", "-1")]
    [InlineData("Worker:PollIntervalSeconds", "86401")] // beyond one day
    [InlineData("Worker:BatchSize", "0")]
    [InlineData("Worker:BatchSize", "-5")]
    [InlineData("Worker:MaxConcurrency", "0")]
    [InlineData("Worker:MaxConcurrency", "257")]
    [InlineData("Worker:StartupDelaySeconds", "-1")]
    [InlineData("Worker:StartupDelaySeconds", "3601")]
    public void rejects_out_of_range_values(string key, string value)
    {
        var act = () => Resolve(new() { [key] = value });

        Should.Throw<OptionsValidationException>(act);
    }

    /// <summary>
    /// A poll interval expressed in milliseconds is the mistake this upper
    /// bound exists to catch: 300000 would otherwise be accepted as three and a
    /// half days of silence.
    /// </summary>
    [Fact]
    public void rejects_a_poll_interval_that_looks_like_milliseconds()
    {
        var act = () => Resolve(new() { ["Worker:PollIntervalSeconds"] = "300000" });

        Should.Throw<OptionsValidationException>(act)
              .Message.ShouldContain(nameof(WorkerOptions.PollIntervalSeconds));
    }

    /// <summary>
    /// The behaviour that matters most: validation runs during host startup,
    /// not lazily on first resolution. For a background worker the difference
    /// is between failing immediately and failing minutes later, after the
    /// process has already reported itself healthy.
    /// </summary>
    [Fact]
    public async Task validation_runs_at_host_startup()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Worker:PollIntervalSeconds"] = "0",
        });
        builder.Services.AddWorkerOptions(builder.Configuration);

        using var host = builder.Build();

        await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public async Task valid_configuration_starts_cleanly()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Worker:PollIntervalSeconds"] = "30",
        });
        builder.Services.AddWorkerOptions(builder.Configuration);

        using var host = builder.Build();

        await host.StartAsync();
        await host.StopAsync();
    }
}
