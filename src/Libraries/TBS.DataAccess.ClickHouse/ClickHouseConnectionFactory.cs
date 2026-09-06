using ClickHouse.Client.ADO;
using Microsoft.Extensions.Configuration;

namespace TBS.DataAccess.ClickHouse;

public class ClickHouseConnectionFactory
{
    private readonly string _connectionString;

    public ClickHouseConnectionFactory(IConfiguration config, string connectionName = "ClickHouseA")
    {
        _connectionString = config.GetConnectionString(connectionName)
            ?? throw new InvalidOperationException($"Connection string '{connectionName}' not found.");
    }

    public ClickHouseConnection CreateConnection() => new(_connectionString);
}