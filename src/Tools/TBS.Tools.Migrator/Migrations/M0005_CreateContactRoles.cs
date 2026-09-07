using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0005, "Create contact_roles table and extend merchant_contacts with role, department, person name, and notes")]
public class M0005_CreateContactRoles : Migration
{
    public override void Up()
    {
        Create.Table("contact_roles")
            .WithColumn("id")         .AsInt32().PrimaryKey().Identity()
            .WithColumn("name")       .AsString().NotNullable().Unique()
            .WithColumn("created_at").AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Insert.IntoTable("contact_roles").Row(new { name = "Owner" });
        Insert.IntoTable("contact_roles").Row(new { name = "Sales" });
        Insert.IntoTable("contact_roles").Row(new { name = "Support" });
        Insert.IntoTable("contact_roles").Row(new { name = "Billing" });
        Insert.IntoTable("contact_roles").Row(new { name = "Technical" });
        Insert.IntoTable("contact_roles").Row(new { name = "Marketing" });
        Insert.IntoTable("contact_roles").Row(new { name = "Other" });

        Alter.Table("merchant_contacts")
            .AddColumn("role_id")     .AsInt32().Nullable().ForeignKey("contact_roles", "id")
            .AddColumn("department")  .AsString().Nullable()
            .AddColumn("person_name") .AsString().Nullable()
            .AddColumn("notes")       .AsString().Nullable();

        Create.Index("ix_merchant_contacts_role_id").OnTable("merchant_contacts").OnColumn("role_id");
    }

    public override void Down()
    {
        Delete.Index("ix_merchant_contacts_role_id").OnTable("merchant_contacts");
        Delete.ForeignKey().FromTable("merchant_contacts").ForeignColumn("role_id").ToTable("contact_roles").PrimaryColumn("id");
        Delete.Column("notes").FromTable("merchant_contacts");
        Delete.Column("person_name").FromTable("merchant_contacts");
        Delete.Column("department").FromTable("merchant_contacts");
        Delete.Column("role_id").FromTable("merchant_contacts");
        Delete.Table("contact_roles");
    }
}
