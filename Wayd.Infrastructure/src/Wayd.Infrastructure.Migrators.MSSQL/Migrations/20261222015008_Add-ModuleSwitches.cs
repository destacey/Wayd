using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <inheritdoc />
public partial class AddModuleSwitches : Migration
{
    /// <summary>
    /// Seeds Product Management and Demand Management on an instance that already has users, from the flags that
    /// switched them before they were modules.
    /// </summary>
    public static readonly string SeedExistingInstancesSql = ModuleSwitchSeed.Sql(
        new("product-management", FormerFlag: "product-management"),
        new("demand-management", FormerFlag: "demand-management"));

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsModuleSwitch",
            schema: "FeatureManagement",
            table: "FeatureFlags");

        migrationBuilder.CreateTable(
            name: "ModuleSwitches",
            schema: "FeatureManagement",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                SystemCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemCreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                SystemLastModified = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemLastModifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModuleSwitches", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ModuleSwitches_Name",
            schema: "FeatureManagement",
            table: "ModuleSwitches",
            column: "Name",
            unique: true);

        migrationBuilder.Sql(SeedExistingInstancesSql);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ModuleSwitches",
            schema: "FeatureManagement");

        migrationBuilder.AddColumn<bool>(
            name: "IsModuleSwitch",
            schema: "FeatureManagement",
            table: "FeatureFlags",
            type: "bit",
            nullable: false,
            defaultValue: false);
    }
}
