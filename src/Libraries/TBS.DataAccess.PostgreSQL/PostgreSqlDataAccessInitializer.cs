using Dapper;

namespace TBS.DataAccess.PostgreSQL;

/// <summary>
/// Global, one-time configuration for Dapper and Npgsql that every consumer of this
/// library depends on.
///
/// This must run before the first query executes. Relying on an individual repository's
/// static constructor is fragile: a service that only uses <i>some</i> of the repositories
/// (TBS.Admin, TBS.Services.ElasticSync, ...) would never trigger it, and Dapper would then silently
/// leave every snake_case-mapped property at its default value.
///
/// <see cref="Ensure"/> is invoked from the static constructor of each repository, so it is
/// applied no matter which repository a given process touches first.
/// </summary>
public static class PostgreSqlDataAccessInitializer
{
    private static readonly object Gate = new();
    private static bool _initialized;

    public static void Ensure()
    {
        if (_initialized) return;

        lock (Gate)
        {
            if (_initialized) return;

            // DB columns are snake_case (Postgres convention, e.g. base_url / settings_json)
            // while the models use PascalCase (BaseUrl / SettingsJson). Without this, Dapper
            // only matches single-word column names.
            DefaultTypeMap.MatchNamesWithUnderscores = true;

            // Make Npgsql return timestamptz columns as DateTime instead of DateTimeOffset,
            // so DateTime properties on the models bind correctly.
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

            _initialized = true;
        }
    }
}
