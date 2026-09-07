using FluentMigrator.Runner;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

var config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false)
    .AddEnvironmentVariables()
    .Build();

var connectionString = config.GetConnectionString("UsersDb")
    ?? throw new InvalidOperationException("UsersDb connection string not found.");

Console.WriteLine("TBS.Web Migrator starting...");
Console.WriteLine($"Target: {connectionString.Split(';')[0]}");

// ── Ordering guard ───────────────────────────────────────────────────────────
// web.* declares foreign keys into identity.users, which is created by the
// ASP.NET Core Identity EF Core migrations that TBS.Web.Api applies at startup.
// Running before that would fail deep inside a CREATE TABLE with a message
// saying nothing about ordering, so it is checked explicitly and retried: in a
// compose start-up the API may still be partway through migrating.
var identityReady = false;

for (var attempt = 1; attempt <= 30 && !identityReady; attempt++)
{
    await using var probe = new NpgsqlConnection(connectionString);
    await probe.OpenAsync();

    await using var cmd = new NpgsqlCommand(
        "SELECT to_regclass('identity.users') IS NOT NULL;", probe);

    identityReady = await cmd.ExecuteScalarAsync() as bool? ?? false;

    if (!identityReady)
    {
        Console.WriteLine($"Waiting for identity.users (attempt {attempt}/30)...");
        await Task.Delay(TimeSpan.FromSeconds(2));
    }
}

if (!identityReady)
{
    Console.Error.WriteLine(
        """
        ERROR: identity.users does not exist in the target database.

        The ASP.NET Core Identity EF Core migrations own the "identity" schema
        and are applied by TBS.Web.Api on startup. This runner creates web.*,
        which holds foreign keys into identity.users, so it cannot proceed.

        Check that TBS.Web.Api started successfully against the same database.
        """);
    return 1;
}

var services = new ServiceCollection()
    .AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Information))
    .AddFluentMigratorCore()
    .ConfigureRunner(rb => rb
        .AddPostgres()
        .WithGlobalConnectionString(connectionString)
        .ScanIn(typeof(Program).Assembly).For.Migrations())
    .BuildServiceProvider();

using var scope = services.CreateScope();
var runner = scope.ServiceProvider.GetRequiredService<IMigrationRunner>();

if (args.Contains("--rollback"))
{
    Console.WriteLine("Rolling back last migration...");
    runner.Rollback(1);
}
else
{
    Console.WriteLine("Applying all pending migrations...");
    runner.MigrateUp();
}

Console.WriteLine("Migration complete.");
return 0;
