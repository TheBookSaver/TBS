using TBS.Web.DataAccess.Models;
using Dapper;

namespace TBS.Web.DataAccess;

/// <inheritdoc cref="IMerchantUserRepository"/>
public sealed class MerchantUserRepository(WebConnectionFactory connections) : IMerchantUserRepository
{
    static MerchantUserRepository() => WebDataAccessInitializer.Ensure();

    public async Task<IReadOnlyList<int>> GetMerchantIdsForUserAsync(
        Guid userId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT merchant_id
            FROM web.merchant_users
            WHERE user_id = @UserId
            ORDER BY merchant_id
            """;

        await using var conn = connections.CreateConnection();
        var rows = await conn.QueryAsync<int>(
            new CommandDefinition(sql, new { UserId = userId }, cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<string?> GetRoleAsync(Guid userId, int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT role
            FROM web.merchant_users
            WHERE user_id = @UserId AND merchant_id = @MerchantId
            """;

        await using var conn = connections.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<string?>(
            new CommandDefinition(sql, new { UserId = userId, MerchantId = merchantId }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<MerchantUser>> GetForMerchantAsync(
        int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, user_id, merchant_id, role, created_at, updated_at
            FROM web.merchant_users
            WHERE merchant_id = @MerchantId
            ORDER BY created_at
            """;

        await using var conn = connections.CreateConnection();
        var rows = await conn.QueryAsync<MerchantUser>(
            new CommandDefinition(sql, new { MerchantId = merchantId }, cancellationToken: ct));

        return rows.AsList();
    }

    public async Task UpsertAsync(Guid userId, int merchantId, string role, CancellationToken ct = default)
    {
        // Guarded here as well as at the API boundary: this method writes the
        // value that every later authorisation decision reads, so an unexpected
        // string must not be able to reach the column.
        if (role is not (MerchantRoles.Owner or MerchantRoles.Manager or MerchantRoles.Viewer))
            throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown merchant role.");

        const string sql = """
            INSERT INTO web.merchant_users (user_id, merchant_id, role)
            VALUES (@UserId, @MerchantId, @Role)
            ON CONFLICT (user_id, merchant_id)
            DO UPDATE SET role = EXCLUDED.role
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(
            new CommandDefinition(sql, new { UserId = userId, MerchantId = merchantId, Role = role }, cancellationToken: ct));
    }

    public async Task RemoveAsync(Guid userId, int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            DELETE FROM web.merchant_users
            WHERE user_id = @UserId AND merchant_id = @MerchantId
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(
            new CommandDefinition(sql, new { UserId = userId, MerchantId = merchantId }, cancellationToken: ct));
    }
}
