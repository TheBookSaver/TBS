using System.Data;
using System.Globalization;
using Dapper;
using NpgsqlTypes;

namespace TBS.Web.DataAccess;

/// <summary>
/// One-time Dapper/Npgsql configuration for the user database, mirroring
/// <c>PostgreSqlDataAccessInitializer</c> in TBS.DataAccess.PostgreSQL.
///
/// The settings applied here are process-wide, not per-library: Dapper's
/// DefaultTypeMap is static and EnableLegacyTimestampBehavior is an AppContext
/// switch. A host that loads both data-access libraries therefore shares one
/// set of values, so the two initializers must agree exactly. Diverging — for
/// example modelling timestamps here as DateTimeOffset — would produce binding
/// failures that depend on which library happened to initialise first, which is
/// close to undebuggable.
///
/// Invoked from each repository's static constructor so it runs regardless of
/// which repository a given process touches first.
/// </summary>
public static class WebDataAccessInitializer
{
    private static readonly object Gate = new();
    private static bool _initialized;

    public static void Ensure()
    {
        if (_initialized) return;

        lock (Gate)
        {
            if (_initialized) return;

            // Columns are snake_case; models are PascalCase.
            DefaultTypeMap.MatchNamesWithUnderscores = true;

            // Return timestamptz as DateTime rather than DateTimeOffset, so the
            // DateTime properties on the models bind correctly.
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

            // Dapper has no built-in handler for DateOnly, so passing one as a
            // parameter throws at runtime rather than failing to compile. It
            // surfaced as ECB rates being fetched successfully and then never
            // persisted, with only a logged error — currency conversion would
            // have been permanently unavailable in production.
            //
            // Registering for DateOnly also covers DateOnly?, which Dapper
            // unwraps to the underlying handler.
            SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());

            _initialized = true;
        }
    }

    /// <summary>
    /// Maps <see cref="DateOnly"/> to and from a PostgreSQL <c>date</c>.
    /// </summary>
    private sealed class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
    {
        public override void SetValue(IDbDataParameter parameter, DateOnly value)
        {
            parameter.Value = value;

            // Stated explicitly rather than inferred. Without it Npgsql can
            // resolve the parameter to timestamp, and comparing a timestamp
            // against a date column silently prevents the unique constraint on
            // (base, quote, ecb_date) from matching — so every refresh would
            // insert a duplicate row instead of upserting.
            if (parameter is Npgsql.NpgsqlParameter npgsql)
                npgsql.NpgsqlDbType = NpgsqlDbType.Date;
        }

        public override DateOnly Parse(object value) => value switch
        {
            DateOnly d => d,
            // Npgsql returns DateOnly for date columns, but a legacy switch or
            // an explicit cast in SQL can still yield DateTime or text.
            DateTime dt => DateOnly.FromDateTime(dt),
            string s => DateOnly.Parse(s, CultureInfo.InvariantCulture),
            _ => throw new DataException(
                $"Cannot convert {value?.GetType().Name ?? "null"} to DateOnly."),
        };
    }
}
