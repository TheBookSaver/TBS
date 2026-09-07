using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace TBS.Web.Identity;

/// <summary>
/// Design-time factory used by the EF Core tooling (dotnet ef migrations).
///
/// This project is a class library with no host, so the tooling cannot build a
/// DbContext on its own. The connection string comes from configuration and
/// there is deliberately no fallback.
///
/// The legacy version fell back to a hardcoded
/// Username=postgres;Password=postgres, justified on the grounds that
/// generating a migration never connects. That is true of "migrations add" but
/// not of "database update", which connects and would silently target whatever
/// happened to be listening on localhost with those credentials. Requiring the
/// connection string turns a subtle wrong-database mistake into an immediate,
/// readable error. See docs/audit-findings.md section 3.2.
/// </summary>
public sealed class TbsIdentityDbContextFactory : IDesignTimeDbContextFactory<TbsIdentityDbContext>
{
    public TbsIdentityDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .AddUserSecrets<TbsIdentityDbContextFactory>(optional: true)
            .Build();

        var connectionString =
            configuration.GetConnectionString("UsersDb")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__UsersDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "No UsersDb connection string. Set ConnectionStrings__UsersDb as an environment " +
                "variable, or add it to user secrets for this project, before running the EF Core " +
                "tooling. There is no default: a fallback would let 'dotnet ef database update' " +
                "connect to an unintended database without saying so.");
        }

        var options = new DbContextOptionsBuilder<TbsIdentityDbContext>()
            .UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations_history", TbsIdentityDbContext.Schema))
            .Options;

        return new TbsIdentityDbContext(options);
    }
}
