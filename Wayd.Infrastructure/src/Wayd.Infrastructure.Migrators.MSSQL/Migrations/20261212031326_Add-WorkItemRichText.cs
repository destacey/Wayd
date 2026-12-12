using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkItemRichText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AcceptanceCriteria",
                schema: "Work",
                table: "WorkItemsExtended",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "Work",
                table: "WorkItemsExtended",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReproSteps",
                schema: "Work",
                table: "WorkItemsExtended",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AcceptanceCriteria",
                schema: "Work",
                table: "WorkItemsExtended");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "Work",
                table: "WorkItemsExtended");

            migrationBuilder.DropColumn(
                name: "ReproSteps",
                schema: "Work",
                table: "WorkItemsExtended");
        }
    }
}
