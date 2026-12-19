using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.Service.Migrations;

/// <inheritdoc />
public partial class AddAdminOrderCreation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>(
            name: "ServiceId",
            schema: "service",
            table: "Orders",
            type: "integer",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AddColumn<bool>(
            name: "IsCustomOrder",
            schema: "service",
            table: "Orders",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "Price",
            schema: "service",
            table: "Orders",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "ServiceName",
            schema: "service",
            table: "Orders",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Summary",
            schema: "service",
            table: "Orders",
            type: "character varying(4000)",
            maxLength: 4000,
            nullable: true);

        // Earlier orders did not store their agreed price or service name.
        // Preserve the currently available catalog values when upgrading.
        migrationBuilder.Sql("""
            UPDATE service."Orders" AS o
            SET "ServiceName" = s."Name",
                "Price" = s."Price",
                "IsCustomOrder" = s."IsUniquePrice"
            FROM service."Services" AS s
            WHERE o."ServiceId" = s."Id";
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM service."Orders" WHERE "ServiceId" IS NULL) THEN
                    RAISE EXCEPTION 'Cannot revert this migration while custom orders without a catalog service exist.';
                END IF;
            END $$;
            """);

        migrationBuilder.DropColumn(
            name: "IsCustomOrder",
            schema: "service",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "Price",
            schema: "service",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "ServiceName",
            schema: "service",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "Summary",
            schema: "service",
            table: "Orders");

        migrationBuilder.AlterColumn<int>(
            name: "ServiceId",
            schema: "service",
            table: "Orders",
            type: "integer",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "integer",
            oldNullable: true);
    }
}
