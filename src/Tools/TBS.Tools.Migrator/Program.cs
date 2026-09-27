using FluentMigrator.Runner;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false)
    .AddEnvironmentVariables()
    .Build();

var connectionString = config.GetConnectionString("PostgreSQL")
    ?? throw new InvalidOperationException("PostgreSQL connection string not found.");

var services = new ServiceCollection()
    .AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Information))
    .AddFluentMigratorCore()
    .ConfigureRunner(rb => rb
        .AddPostgres()
        .WithGlobalConnectionString(connectionString)
        .ScanIn(typeof(Program).Assembly).For.Migrations())
    .BuildServiceProvider();

Console.WriteLine("The Book Saver Migrator starting...");
Console.WriteLine($"Target: {connectionString.Split(';')[0]}");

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

// Development sample data. Opt-in only: this must never run as part of a normal deployment,
// which is why it is a flag here rather than a migration.
if (args.Contains("--seed-dev"))
{
    Console.WriteLine();
    Console.WriteLine("Seeding DEVELOPMENT sample data (Dubray Books fiction catalogue)...");
    Console.WriteLine("  This data was read from a public website, not from a merchant feed.");
    Console.WriteLine("  Prices are a stale snapshot. Do not publish it.");
    Console.WriteLine();

    await TBS.Tools.Migrator.DevSeed.DubrayDevSeed.RunAsync(connectionString);

    Console.WriteLine("Development seed complete.");
}