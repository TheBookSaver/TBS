using TBS.DataModel.Models.Merchant;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class MerchantRepository(
    IConfiguration configuration,
    ILogger<MerchantRepository> logger) : IMerchantRepository
{
    static MerchantRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<IReadOnlyList<Merchant>> GetActiveAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT m.*, s.id, s.merchant_id, s.name, s.external_id,
                          s.publishing_active, s.notes, s.tags, s.created_at, s.updated_at,
                   c.id, c.merchant_id, c.type, c.value, c.is_primary, c.created_at,
                   v.merchant_id, v.site_code, v.is_listed
            FROM   merchants m
            LEFT JOIN sub_merchants s          ON s.merchant_id = m.id
            LEFT JOIN merchant_contacts c      ON c.merchant_id = m.id
            LEFT JOIN merchant_site_versions v ON v.merchant_id = m.id
            WHERE  EXISTS (SELECT 1 FROM merchant_feeds f WHERE f.merchant_id = m.id AND f.is_active = TRUE)
            ORDER  BY m.id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var merchantDict = new Dictionary<int, Merchant>();

        await conn.QueryAsync<Merchant, SubMerchant, MerchantContact, MerchantSiteVersion, Merchant>(
            sql,
            (merchant, sub, contact, site) =>
            {
                if (!merchantDict.TryGetValue(merchant.Id, out var existing))
                {
                    existing = merchant;
                    merchantDict[merchant.Id] = existing;
                }
                if (sub is not null && !existing.SubMerchants.Any(x => x.Id == sub.Id))
                    existing.SubMerchants.Add(sub);
                if (contact is not null && !existing.Contacts.Any(x => x.Id == contact.Id))
                    existing.Contacts.Add(contact);
                if (site is not null && !existing.SiteVersions.Any(x => x.SiteCode == site.SiteCode))
                    existing.SiteVersions.Add(site);
                return existing;
            },
            splitOn: "id,id,merchant_id");

        logger.LogDebug("Loaded {Count} active merchants", merchantDict.Count);
        return merchantDict.Values.ToList();
    }

    public async Task<IReadOnlyList<Merchant>> GetAllAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM merchants ORDER BY id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var merchants = await conn.QueryAsync<Merchant>(sql);
        logger.LogDebug("Loaded {Count} merchants", merchants.Count());
        return merchants.ToList();
    }

    public async Task<Merchant?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM merchants WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Merchant>(sql, new { Id = id });
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        const string sql = "DELETE FROM merchants WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = id });
        logger.LogInformation("Deleted merchant {Id}", id);
    }

    public async Task<int> InsertAsync(Merchant merchant, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO merchants
                (name, slogan, website_url, logo_url, countries,
                 scraping_active, publishing_active, cover_rehosting_permitted,
                 notes, tags)
            VALUES
                (@Name, @Slogan, @WebsiteUrl, @LogoUrl, @Countries,
                 @ScrapingActive, @PublishingActive, @CoverRehostingPermitted,
                 @Notes, @Tags)
            RETURNING id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var newId = await conn.ExecuteScalarAsync<int>(sql, merchant, tx);

        await tx.CommitAsync(ct);
        logger.LogInformation("Inserted merchant {Name} with id {Id}", merchant.Name, newId);
        return newId;
    }

    public async Task UpdateAsync(Merchant merchant, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE merchants SET
                name              = @Name,
                slogan            = @Slogan,
                website_url       = @WebsiteUrl,
                logo_url          = @LogoUrl,
                countries         = @Countries,
                scraping_active   = @ScrapingActive,
                publishing_active = @PublishingActive,
                cover_rehosting_permitted = @CoverRehostingPermitted,
                notes             = @Notes,
                tags              = @Tags
            WHERE id = @Id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, merchant);
        logger.LogInformation("Updated merchant {Id}", merchant.Id);
    }
}
