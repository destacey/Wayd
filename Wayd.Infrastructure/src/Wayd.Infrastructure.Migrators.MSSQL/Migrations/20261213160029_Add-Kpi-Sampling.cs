using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <inheritdoc />
public partial class _20261213160029_AddKpiSampling : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SampleOutlierMethod",
            schema: "Kpis",
            table: "Kpis",
            type: "varchar(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "SamplePercentile",
            schema: "Kpis",
            table: "Kpis",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SampleStatistic",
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
            name: "SampleOutlierMethod",
            schema: "Kpis",
            table: "Kpis");

        migrationBuilder.DropColumn(
            name: "SamplePercentile",
            schema: "Kpis",
            table: "Kpis");

        migrationBuilder.DropColumn(
            name: "SampleStatistic",
            schema: "Kpis",
            table: "Kpis");
    }
}
