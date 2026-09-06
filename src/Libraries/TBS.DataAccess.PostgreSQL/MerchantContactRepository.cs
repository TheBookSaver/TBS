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

public class MerchantContactRepository(
    IConfiguration configuration,
    ILogger<MerchantContactRepository> logger) : IMerchantContactRepository
{
    static MerchantContactRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<IReadOnlyList<MerchantContact>> GetByMerchantIdAsync(int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT c.id, c.merchant_id, c.type, c.value, c.is_primary,
                   c.role_id, r.name AS role_name, c.department, c.person_name, c.notes, c.created_at
            FROM   merchant_contacts c
            LEFT   JOIN contact_roles r ON r.id = c.role_id
            WHERE  c.merchant_id = @MerchantId
            ORDER  BY c.is_primary DESC, c.id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var contacts = await conn.QueryAsync<MerchantContact>(sql, new { MerchantId = merchantId });
        return contacts.ToList();
    }

    public async Task<int> InsertAsync(MerchantContact contact, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO merchant_contacts
                (merchant_id, type, value, is_primary, role_id, department, person_name, notes)
            VALUES
                (@MerchantId, @Type, @Value, @IsPrimary, @RoleId, @Department, @PersonName, @Notes)
            RETURNING id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var newId = await conn.ExecuteScalarAsync<int>(sql, contact);
        logger.LogInformation("Inserted contact {Id} for merchant {MerchantId}", newId, contact.MerchantId);
        return newId;
    }

    public async Task UpdateAsync(MerchantContact contact, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE merchant_contacts SET
                type        = @Type,
                value       = @Value,
                is_primary  = @IsPrimary,
                role_id     = @RoleId,
                department  = @Department,
                person_name = @PersonName,
                notes       = @Notes
            WHERE id = @Id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, contact);
        logger.LogInformation("Updated contact {Id}", contact.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        const string sql = "DELETE FROM merchant_contacts WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = id });
        logger.LogInformation("Deleted contact {Id}", id);
    }
}
