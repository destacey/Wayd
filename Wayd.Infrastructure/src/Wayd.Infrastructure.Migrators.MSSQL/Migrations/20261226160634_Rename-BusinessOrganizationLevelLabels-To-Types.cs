using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <inheritdoc />
public partial class _20261226160634_RenameBusinessOrganizationLevelLabelsToTypes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Organizations_LevelLabels_LevelLabelId",
            schema: "BusinessOrganizations",
            table: "Organizations");

        migrationBuilder.DropPrimaryKey(
            name: "PK_LevelLabels",
            schema: "BusinessOrganizations",
            table: "LevelLabels");

        migrationBuilder.RenameTable(
            name: "LevelLabels",
            schema: "BusinessOrganizations",
            newName: "OrganizationTypes",
            newSchema: "BusinessOrganizations");

        migrationBuilder.RenameIndex(
            name: "IX_LevelLabels_Name",
            schema: "BusinessOrganizations",
            table: "OrganizationTypes",
            newName: "IX_OrganizationTypes_Name");

        migrationBuilder.RenameColumn(
            name: "LevelLabelId",
            schema: "BusinessOrganizations",
            table: "Organizations",
            newName: "TypeId");

        migrationBuilder.RenameIndex(
            name: "IX_Organizations_LevelLabelId",
            schema: "BusinessOrganizations",
            table: "Organizations",
            newName: "IX_Organizations_TypeId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_OrganizationTypes",
            schema: "BusinessOrganizations",
            table: "OrganizationTypes",
            column: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_Organizations_OrganizationTypes_TypeId",
            schema: "BusinessOrganizations",
            table: "Organizations",
            column: "TypeId",
            principalSchema: "BusinessOrganizations",
            principalTable: "OrganizationTypes",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Organizations_OrganizationTypes_TypeId",
            schema: "BusinessOrganizations",
            table: "Organizations");

        migrationBuilder.DropPrimaryKey(
            name: "PK_OrganizationTypes",
            schema: "BusinessOrganizations",
            table: "OrganizationTypes");

        migrationBuilder.RenameTable(
            name: "OrganizationTypes",
            schema: "BusinessOrganizations",
            newName: "LevelLabels",
            newSchema: "BusinessOrganizations");

        migrationBuilder.RenameIndex(
            name: "IX_OrganizationTypes_Name",
            schema: "BusinessOrganizations",
            table: "LevelLabels",
            newName: "IX_LevelLabels_Name");

        migrationBuilder.RenameColumn(
            name: "TypeId",
            schema: "BusinessOrganizations",
            table: "Organizations",
            newName: "LevelLabelId");

        migrationBuilder.RenameIndex(
            name: "IX_Organizations_TypeId",
            schema: "BusinessOrganizations",
            table: "Organizations",
            newName: "IX_Organizations_LevelLabelId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_LevelLabels",
            schema: "BusinessOrganizations",
            table: "LevelLabels",
            column: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_Organizations_LevelLabels_LevelLabelId",
            schema: "BusinessOrganizations",
            table: "Organizations",
            column: "LevelLabelId",
            principalSchema: "BusinessOrganizations",
            principalTable: "LevelLabels",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }
}
