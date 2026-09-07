using Microsoft.Extensions.Configuration;
using Npgsql;

namespace TBS.Web.DataAccess;

/// <summary>
/// Creates connections to the user database (thebooksaver_users).
///
/// Deliberately reads a differently named connection string ("UsersDb") from
/// the operational library's ("PostgreSQL"). The two point at separate
/// instances, and a copy-paste that silently aimed website queries at the
/// catalogue database — or worse, the reverse — is exactly the failure the
/// naming split is there to prevent.
/// </summary>
public sealed class WebConnectionFactory
{
    public const string ConnectionStringName = "UsersDb";

    private readonly string _connectionString;

    public WebConnectionFactory(IConfiguration config)
    {
        _connectionString = config.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' not found.");
    }

    public NpgsqlConnection CreateConnection() => new(_connectionString);
}
