using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TBS.ServiceDefaults.HealthChecks;

namespace TBS.ServiceDefaults.Tests.HealthChecks;

/// <summary>
/// These probes replace the legacy solution's empty <c>AddHealthChecks()</c>,
/// which mapped /health and returned 200 regardless of datastore state.
///
/// The registration path is what is tested here: that a missing or malformed
/// connection string fails at registration with a message naming the culprit,
/// rather than producing a probe that silently never fires. Probe execution
/// itself needs a live dependency and belongs in integration tests.
/// </summary>
public class HealthCheckRegistrationExtensionsTests
{
    private static IHealthChecksBuilder BuilderFor(Dictionary<string, string?> settings, out IConfiguration configuration)
    {
        configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddHealthChecks();
    }

    public class PostgreSql
    {
        [Fact]
        public void registers_when_the_connection_string_is_present()
        {
            var builder = BuilderFor(new()
            {
                ["ConnectionStrings:PostgreSQL"] = "Host=localhost;Port=5432;Database=tbs;Username=tbs",
            }, out var configuration);

            Should.NotThrow(() => builder.AddPostgreSqlCheck(configuration));
        }

        [Fact]
        public void throws_a_named_error_when_the_connection_string_is_missing()
        {
            var builder = BuilderFor([], out var configuration);

            Should.Throw<InvalidOperationException>(() => builder.AddPostgreSqlCheck(configuration))
                  .Message.ShouldContain("PostgreSQL");
        }
    }

    public class ClickHouse
    {
        [Fact]
        public void registers_when_the_connection_string_is_present()
        {
            var builder = BuilderFor(new()
            {
                ["ConnectionStrings:ClickHouseA"] = "Host=clickhouse-a;Port=8123;Database=thebooksaver",
            }, out var configuration);

            Should.NotThrow(() => builder.AddClickHouseCheck(configuration, "ClickHouseA"));
        }

        /// <summary>
        /// Port is optional; ClickHouse's HTTP interface defaults to 8123, which
        /// is the port /ping listens on.
        /// </summary>
        [Fact]
        public void tolerates_a_connection_string_without_an_explicit_port()
        {
            var builder = BuilderFor(new()
            {
                ["ConnectionStrings:ClickHouseB"] = "Host=clickhouse-b;Database=thebooksaver_rt",
            }, out var configuration);

            Should.NotThrow(() => builder.AddClickHouseCheck(configuration, "ClickHouseB"));
        }

        [Fact]
        public void throws_when_the_connection_string_is_missing()
        {
            var builder = BuilderFor([], out var configuration);

            Should.Throw<InvalidOperationException>(
                () => builder.AddClickHouseCheck(configuration, "ClickHouseA"))
                .Message.ShouldContain("ClickHouseA");
        }

        [Fact]
        public void throws_when_the_connection_string_has_no_host()
        {
            var builder = BuilderFor(new()
            {
                ["ConnectionStrings:ClickHouseA"] = "Database=thebooksaver;Username=tbs",
            }, out var configuration);

            Should.Throw<InvalidOperationException>(
                () => builder.AddClickHouseCheck(configuration, "ClickHouseA"))
                .Message.ShouldContain("Host");
        }

        [Fact]
        public void throws_when_the_port_is_not_numeric()
        {
            var builder = BuilderFor(new()
            {
                ["ConnectionStrings:ClickHouseA"] = "Host=clickhouse-a;Port=not-a-port",
            }, out var configuration);

            Should.Throw<InvalidOperationException>(
                () => builder.AddClickHouseCheck(configuration, "ClickHouseA"))
                .Message.ShouldContain("Port");
        }
    }

    public class Elasticsearch
    {
        [Fact]
        public void registers_when_the_url_is_present()
        {
            var builder = BuilderFor(new()
            {
                ["Elasticsearch:Url"] = "http://elasticsearch:9200",
            }, out var configuration);

            Should.NotThrow(() => builder.AddElasticsearchCheck(configuration));
        }

        [Fact]
        public void throws_when_the_url_is_missing()
        {
            var builder = BuilderFor([], out var configuration);

            Should.Throw<InvalidOperationException>(() => builder.AddElasticsearchCheck(configuration))
                  .Message.ShouldContain("Elasticsearch:Url");
        }

        /// <summary>
        /// "elasticsearch:9200" is a valid absolute URI as far as
        /// <see cref="Uri.TryCreate(string, UriKind, out Uri)"/> is concerned:
        /// it parses as scheme "elasticsearch" with path "9200". Checking
        /// absoluteness alone would let it through and produce a health check
        /// that could never succeed. The scheme must be validated too.
        /// </summary>
        [Theory]
        [InlineData("elasticsearch:9200")] // parses as a custom scheme
        [InlineData("//elasticsearch:9200")] // protocol-relative
        [InlineData("/_cluster/health")] // relative path
        [InlineData("file:///etc/passwd")] // absolute, but not HTTP
        [InlineData("ftp://elasticsearch:9200")]
        public void throws_when_the_url_is_not_an_http_url(string url)
        {
            var builder = BuilderFor(new()
            {
                ["Elasticsearch:Url"] = url,
            }, out var configuration);

            Should.Throw<InvalidOperationException>(() => builder.AddElasticsearchCheck(configuration))
                  .Message.ShouldContain("http");
        }

        [Fact]
        public void accepts_an_https_url()
        {
            var builder = BuilderFor(new()
            {
                ["Elasticsearch:Url"] = "https://elasticsearch.internal:9243",
            }, out var configuration);

            Should.NotThrow(() => builder.AddElasticsearchCheck(configuration));
        }
    }

    /// <summary>
    /// Readiness probes must carry the "ready" tag, because that tag is what
    /// MapTbsDefaultEndpoints filters on to separate readiness from liveness.
    /// An untagged probe would be silently excluded from /health/ready.
    /// </summary>
    [Fact]
    public void registered_probes_are_tagged_for_readiness()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:PostgreSQL"] = "Host=localhost;Database=tbs",
            ["ConnectionStrings:ClickHouseA"] = "Host=clickhouse-a;Port=8123",
            ["Elasticsearch:Url"] = "http://elasticsearch:9200",
        }).Build();

        services.AddHealthChecks()
                .AddPostgreSqlCheck(configuration)
                .AddClickHouseCheck(configuration, "ClickHouseA")
                .AddElasticsearchCheck(configuration);

        var registrations = services.BuildServiceProvider()
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations;

        registrations.Count.ShouldBe(3);
        registrations.ShouldAllBe(r => r.Tags.Contains("ready"));
    }
}
