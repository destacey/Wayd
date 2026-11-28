using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkExternalSystems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkExternalSystems",
                schema: "Work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Connector = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    SystemId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Watermarks = table.Column<string>(type: "varchar(1024)", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    SprintUrlTemplate = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    WorkItemUrlTemplate = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    WorkspaceUrlTemplate = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkExternalSystems", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkExternalSystems_Connector_SystemId",
                schema: "Work",
                table: "WorkExternalSystems",
                columns: new[] { "Connector", "SystemId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkExternalSystems",
                schema: "Work");
        }
    }
}
