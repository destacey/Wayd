using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <inheritdoc />
public partial class _20261228014956_AddElevationHistoryIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_ActivityLogs_Elevations",
            schema: "App",
            table: "ActivityLogs",
            columns: new[] { "EventType", "Timestamp", "Ordinal" },
            filter: "[EventType] IN ('ApplicationUserElevationStartedEvent', 'ApplicationUserElevationAreasAddedEvent')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ActivityLogs_Elevations",
            schema: "App",
            table: "ActivityLogs");
    }
}
