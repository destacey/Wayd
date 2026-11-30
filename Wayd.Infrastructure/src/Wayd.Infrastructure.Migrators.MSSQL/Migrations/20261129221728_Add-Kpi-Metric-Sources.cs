using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations
{
    /// <inheritdoc />
    public partial class AddKpiMetricSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ComputedAt",
                schema: "Kpis",
                table: "Measurements",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ComputedValue",
                schema: "Kpis",
                table: "Measurements",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "State",
                schema: "Kpis",
                table: "Measurements",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetricCode",
                schema: "Kpis",
                table: "Kpis",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SnapshotFrequency",
                schema: "Kpis",
                table: "Kpis",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SnapshotWeekday",
                schema: "Kpis",
                table: "Kpis",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ComputedAt",
                schema: "Kpis",
                table: "Measurements");

            migrationBuilder.DropColumn(
                name: "ComputedValue",
                schema: "Kpis",
                table: "Measurements");

            migrationBuilder.DropColumn(
                name: "State",
                schema: "Kpis",
                table: "Measurements");

            migrationBuilder.DropColumn(
                name: "MetricCode",
                schema: "Kpis",
                table: "Kpis");

            migrationBuilder.DropColumn(
                name: "SnapshotFrequency",
                schema: "Kpis",
                table: "Kpis");

            migrationBuilder.DropColumn(
                name: "SnapshotWeekday",
                schema: "Kpis",
                table: "Kpis");
        }
    }
}
