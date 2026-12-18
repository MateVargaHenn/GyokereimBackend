using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.Service.Migrations;

/// <inheritdoc />
public partial class UpdateServicePricing : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsUniquePrice",
            schema: "service",
            table: "Services",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "OriginalPrice",
            schema: "service",
            table: "Services",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsUniquePrice",
            schema: "service",
            table: "Services");

        migrationBuilder.DropColumn(
            name: "OriginalPrice",
            schema: "service",
            table: "Services");
    }
}
