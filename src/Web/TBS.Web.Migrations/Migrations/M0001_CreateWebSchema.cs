using FluentMigrator;

namespace TBS.Web.Migrations.Migrations;

/// <summary>
/// Bootstraps the user database: creates the "web" schema and the shared
/// set_updated_at() trigger function.
///
/// The "identity" schema is deliberately NOT created here — it is owned by the
/// ASP.NET Core Identity EF Core migrations, which must run before this runner.
/// Creating it from both tools would make ownership ambiguous.
/// </summary>
[Migration(0001, "Create web schema and shared trigger function")]
public class M0001_CreateWebSchema : Migration
{
    public override void Up()
    {
        Create.Schema("web");

        // Mirrors the function of the same name in the operational database so
        // updated_at semantics are identical across both, but defined
        // independently because these are separate database instances.
        Execute.Sql("""
            CREATE OR REPLACE FUNCTION set_updated_at()
            RETURNS TRIGGER AS $$
            BEGIN
                NEW.updated_at = now();
                RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;
            """);
    }

    public override void Down()
    {
        Execute.Sql("DROP FUNCTION IF EXISTS set_updated_at();");
        Delete.Schema("web");
    }
}
