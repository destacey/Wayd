using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations
{
    /// <inheritdoc />
    public partial class KeyIdentityMappingsBySystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ExternalIdentityMappings_ConnectionId_ExternalId",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings");

            migrationBuilder.DropIndex(
                name: "IX_ExternalIdentityMappings_ConnectionId_Status",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings");

            migrationBuilder.AddColumn<string>(
                name: "SystemId",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExternalIdentityMappings_ConnectionId_ExternalId",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings",
                columns: new[] { "ConnectionId", "ExternalId" },
                unique: true,
                filter: "[SystemId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalIdentityMappings_Connector_SystemId_ExternalId",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings",
                columns: new[] { "Connector", "SystemId", "ExternalId" },
                unique: true,
                filter: "[SystemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalIdentityMappings_Connector_SystemId_Status",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings",
                columns: new[] { "Connector", "SystemId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ExternalIdentityMappings_ConnectionId_ExternalId",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings");

            migrationBuilder.DropIndex(
                name: "IX_ExternalIdentityMappings_Connector_SystemId_ExternalId",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings");

            migrationBuilder.DropIndex(
                name: "IX_ExternalIdentityMappings_Connector_SystemId_Status",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings");

            migrationBuilder.DropColumn(
                name: "SystemId",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalIdentityMappings_ConnectionId_ExternalId",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings",
                columns: new[] { "ConnectionId", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExternalIdentityMappings_ConnectionId_Status",
                schema: "AppIntegrations",
                table: "ExternalIdentityMappings",
                columns: new[] { "ConnectionId", "Status" });
        }
    }
}
