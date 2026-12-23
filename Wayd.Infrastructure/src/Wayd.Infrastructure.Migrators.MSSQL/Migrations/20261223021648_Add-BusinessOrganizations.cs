using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <inheritdoc />
public partial class _20261223021648_AddBusinessOrganizations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "BusinessOrganizations");

        migrationBuilder.CreateTable(
            name: "LevelLabels",
            schema: "BusinessOrganizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Description = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                Order = table.Column<int>(type: "int", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                SystemCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemCreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                SystemLastModified = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemLastModifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LevelLabels", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Organizations",
            schema: "BusinessOrganizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Key = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Code = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                Description = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                LevelLabelId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                IsRoot = table.Column<bool>(type: "bit", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                SystemCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemCreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                SystemLastModified = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemLastModifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Organizations", x => x.Id);
                table.UniqueConstraint("AK_Organizations_Key", x => x.Key);
                table.ForeignKey(
                    name: "FK_Organizations_LevelLabels_LevelLabelId",
                    column: x => x.LevelLabelId,
                    principalSchema: "BusinessOrganizations",
                    principalTable: "LevelLabels",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ParentPeriods",
            schema: "BusinessOrganizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SystemCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemCreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                SystemLastModified = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemLastModifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                End = table.Column<DateTime>(type: "date", nullable: true),
                Start = table.Column<DateTime>(type: "date", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ParentPeriods", x => x.Id);
                table.ForeignKey(
                    name: "FK_ParentPeriods_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalSchema: "BusinessOrganizations",
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ParentPeriods_Organizations_ParentId",
                    column: x => x.ParentId,
                    principalSchema: "BusinessOrganizations",
                    principalTable: "Organizations",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_LevelLabels_Name",
            schema: "BusinessOrganizations",
            table: "LevelLabels",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Organizations_Code",
            schema: "BusinessOrganizations",
            table: "Organizations",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Organizations_IsRoot",
            schema: "BusinessOrganizations",
            table: "Organizations",
            column: "IsRoot",
            unique: true,
            filter: "[IsRoot] = 1");

        migrationBuilder.CreateIndex(
            name: "IX_Organizations_LevelLabelId",
            schema: "BusinessOrganizations",
            table: "Organizations",
            column: "LevelLabelId");

        migrationBuilder.CreateIndex(
            name: "IX_ParentPeriods_OrganizationId_Start",
            schema: "BusinessOrganizations",
            table: "ParentPeriods",
            columns: new[] { "OrganizationId", "Start" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ParentPeriods_ParentId",
            schema: "BusinessOrganizations",
            table: "ParentPeriods",
            column: "ParentId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ParentPeriods",
            schema: "BusinessOrganizations");

        migrationBuilder.DropTable(
            name: "Organizations",
            schema: "BusinessOrganizations");

        migrationBuilder.DropTable(
            name: "LevelLabels",
            schema: "BusinessOrganizations");
    }
}
