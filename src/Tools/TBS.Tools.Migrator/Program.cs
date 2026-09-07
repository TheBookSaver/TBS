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