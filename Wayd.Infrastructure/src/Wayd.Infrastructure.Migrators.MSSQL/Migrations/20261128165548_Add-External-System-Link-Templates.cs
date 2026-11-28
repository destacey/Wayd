using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations
{
    /// <inheritdoc />
    public partial class AddExternalSystemLinkTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SprintUrlTemplate",
                schema: "AppIntegrations",
                table: "ExternalSystems",
                type: "nvarchar(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkItemUrlTemplate",
                schema: "AppIntegrations",
                table: "ExternalSystems",
                type: "nvarchar(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkspaceUrlTemplate",
                schema: "AppIntegrations",
                table: "ExternalSystems",
                type: "nvarchar(1024)",
                maxLength: 1024,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SprintUrlTemplate",
                schema: "AppIntegrations",
                table: "ExternalSystems");

            migrationBuilder.DropColumn(
                name: "WorkItemUrlTemplate",
                schema: "AppIntegrations",
                table: "ExternalSystems");

            migrationBuilder.DropColumn(
                name: "WorkspaceUrlTemplate",
                schema: "AppIntegrations",
                table: "ExternalSystems");
        }
    }
}
