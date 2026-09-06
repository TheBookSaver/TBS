using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Merchant;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class ContactRoleRepository(
    IConfiguration configuration,
    ILogger<ContactRoleRepository> logger) : IContactRoleRepository
{
    static ContactRoleRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<IReadOnlyList<ContactRole>> GetAllAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, name, created_at
            FROM   contact_roles
            ORDER  BY name
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var roles = await conn.QueryAsync<ContactRole>(sql);
        return roles.ToList();
    }

    public async Task<int> InsertAsync(ContactRole role, CancellationToken ct = default)
    {
        const string sql = "INSERT INTO contact_roles (name) VALUES (@Name) RETURNING id";

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var newId = await conn.ExecuteScalarAsync<int>(sql, role);
        logger.LogInformation("Inserted contact role {Id} ({Name})", newId, role.Name);
        return newId;
    }

    public async Task UpdateAsync(ContactRole role, CancellationToken ct = default)
    {
        const string sql = "UPDATE contact_roles SET name = @Name WHERE id = @Id";

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, role);
        logger.LogInformation("Updated contact role {Id}", role.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        const string sql = "DELETE FROM contact_roles WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = id });
        logger.LogInformation("Deleted contact role {Id}", id);
    }
}
