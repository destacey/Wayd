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

    /// <summary>
    /// Gives each module's former flag the module's state, creating the flag where the instance never had it, so the
    /// earlier version switches the module as it was left and upgrading again seeds it the same. The earlier version
    /// brings the names, descriptions and groups written here in line with its own definitions as it starts.
    /// </summary>
    public const string RestoreFormerFlagsSql = """
        UPDATE f SET [IsEnabled] = s.[IsEnabled], [IsArchived] = 0
        FROM [FeatureManagement].[FeatureFlags] f
        INNER JOIN [FeatureManagement].[ModuleSwitches] s ON s.[Name] = f.[Name]
        WHERE s.[Name] IN (N'product-management', N'demand-management');

        INSERT INTO [FeatureManagement].[FeatureFlags]
            ([Name], [DisplayName], [Module], [IsEnabled], [IsArchived], [SystemCreated], [SystemLastModified])
        SELECT
            s.[Name],
            CASE s.[Name] WHEN N'product-management' THEN N'Product Management' ELSE N'Demand Management' END,
            CASE s.[Name] WHEN N'product-management' THEN N'ProductManagement' ELSE N'DemandManagement' END,
            s.[IsEnabled], 0, SYSUTCDATETIME(), SYSUTCDATETIME()
        FROM [FeatureManagement].[ModuleSwitches] s
        WHERE s.[Name] IN (N'product-management', N'demand-management')
            AND NOT EXISTS (SELECT 1 FROM [FeatureManagement].[FeatureFlags] f WHERE f.[Name] = s.[Name]);
        """;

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
        migrationBuilder.Sql(RestoreFormerFlagsSql);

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
