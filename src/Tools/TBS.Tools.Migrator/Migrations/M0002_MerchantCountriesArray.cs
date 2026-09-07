using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0002, "Convert merchants.country into a multi-value countries array")]
public class M0002_MerchantCountriesArray : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE merchants ALTER COLUMN country DROP DEFAULT;
            ALTER TABLE merchants ALTER COLUMN country TYPE TEXT[]
                USING CASE WHEN country IS NULL THEN '{}'::text[] ELSE ARRAY[country]::text[] END;
            ALTER TABLE merchants ALTER COLUMN country SET NOT NULL;
            ALTER TABLE merchants ALTER COLUMN country SET DEFAULT '{}';
            ALTER TABLE merchants RENAME COLUMN country TO countries;
            """);
    }

    public override void Down()
    {
        Execute.Sql("""
            ALTER TABLE merchants RENAME COLUMN countries TO country;
            ALTER TABLE merchants ALTER COLUMN country DROP DEFAULT;
            ALTER TABLE merchants ALTER COLUMN country DROP NOT NULL;
            ALTER TABLE merchants ALTER COLUMN country TYPE CHAR(2)
                USING CASE WHEN array_length(country, 1) > 0 THEN country[1] ELSE NULL END;
            """);
    }
}
