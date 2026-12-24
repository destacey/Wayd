using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <inheritdoc />
public partial class _20261223152223_AddRecordOwnerships : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RecordOwnerships",
            schema: "BusinessOrganizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubjectType = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                SubjectAggregateType = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false),
                SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecordOwnerships", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RecordOwnerPeriods",
            schema: "BusinessOrganizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SystemCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemCreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                SystemLastModified = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemLastModifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                End = table.Column<DateTime>(type: "date", nullable: true),
                Start = table.Column<DateTime>(type: "date", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecordOwnerPeriods", x => x.Id);
                table.ForeignKey(
                    name: "FK_RecordOwnerPeriods_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalSchema: "BusinessOrganizations",
                    principalTable: "Organizations",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_RecordOwnerPeriods_RecordOwnerships_OwnershipId",
                    column: x => x.OwnershipId,
                    principalSchema: "BusinessOrganizations",
                    principalTable: "RecordOwnerships",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecordOwnerPeriods_OrganizationId",
            schema: "BusinessOrganizations",
            table: "RecordOwnerPeriods",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_RecordOwnerPeriods_OwnershipId_Start",
            schema: "BusinessOrganizations",
            table: "RecordOwnerPeriods",
            columns: new[] { "OwnershipId", "Start" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RecordOwnerships_SubjectType_SubjectId",
            schema: "BusinessOrganizations",
            table: "RecordOwnerships",
            columns: new[] { "SubjectType", "SubjectId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RecordOwnerPeriods",
            schema: "BusinessOrganizations");

        migrationBuilder.DropTable(
            name: "RecordOwnerships",
            schema: "BusinessOrganizations");
    }
}
