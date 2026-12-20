using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <inheritdoc />
public partial class _20261220161321_AddMetricSets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MetricSets",
            schema: "Kpis",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubjectType = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Metrics = table.Column<string>(type: "nvarchar(max)", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MetricSets", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MetricSets_SubjectType_SubjectId",
            schema: "Kpis",
            table: "MetricSets",
            columns: new[] { "SubjectType", "SubjectId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MetricSets",
            schema: "Kpis");
    }
}
