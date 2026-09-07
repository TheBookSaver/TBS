using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace TBS.Web.Identity;

/// <summary>
/// EF Core context owning the "identity" schema.
///
/// The naming here is not cosmetic. web.merchant_users, web.wishlist_items,
/// web.consent_records and web.affiliate_clicks all declare foreign keys to
/// identity.users(id), so the table must be named exactly that. Reverting to
/// EF's defaults (dbo.AspNetUsers, PascalCase "Id") would break every one of
/// those constraints.
///
/// This context owns identity.* and nothing else. All other tables belong to
/// TBS.Web.Migrations and are reached through Dapper.
/// </summary>
public sealed class TbsIdentityDbContext(DbContextOptions<TbsIdentityDbContext> options)
    : IdentityDbContext<TbsUser, TbsRole, Guid>(options)
{
    public const string Schema = "identity";

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);

        // Explicit table names rather than EF's AspNet* defaults, so the schema
        // reads consistently with the rest of the database.
        builder.Entity<TbsUser>().ToTable("users", Schema);
        builder.Entity<TbsRole>().ToTable("roles", Schema);
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles", Schema);
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims", Schema);
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins", Schema);
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens", Schema);
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims", Schema);

        // Columns, keys and indexes are converted in bulk. Doing this by hand
        // for every inherited Identity property would be long and easy to get
        // subtly wrong, and a single missed column surfaces only at runtime.
        foreach (var entity in builder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
                property.SetColumnName(ToSnakeCase(property.Name));

            foreach (var key in entity.GetKeys())
                key.SetName(ToSnakeCase(key.GetName() ?? string.Empty));

            foreach (var fk in entity.GetForeignKeys())
                fk.SetConstraintName(ToSnakeCase(fk.GetConstraintName() ?? string.Empty));

            foreach (var index in entity.GetIndexes())
                index.SetDatabaseName(ToSnakeCase(index.GetDatabaseName() ?? string.Empty));
        }

        builder.Entity<TbsUser>(b =>
        {
            b.Property(u => u.DisplayName).HasMaxLength(128);
            // ISO 4217 and ISO 3166-1 alpha-2 respectively.
            b.Property(u => u.PreferredCurrency).HasMaxLength(3);
            b.Property(u => u.PreferredCountry).HasMaxLength(2);
        });
    }

    /// <summary>
    /// "NormalizedUserName" -> "normalized_user_name".
    ///
    /// Digits are treated as part of the preceding word, so "Sha256" stays
    /// "sha256" rather than becoming "sha_256". Consecutive capitals are
    /// handled so an acronym does not explode into single letters.
    /// </summary>
    private static string ToSnakeCase(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;

        var sb = new StringBuilder(name.Length + 8);

        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];

            if (char.IsUpper(c))
            {
                var previousIsLower = i > 0 && char.IsLower(name[i - 1]);
                var nextIsLower = i + 1 < name.Length && char.IsLower(name[i + 1]);

                if (i > 0 && (previousIsLower || nextIsLower))
                    sb.Append('_');

                sb.Append(char.ToLowerInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}
