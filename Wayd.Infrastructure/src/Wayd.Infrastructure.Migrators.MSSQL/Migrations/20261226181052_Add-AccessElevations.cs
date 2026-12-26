using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <inheritdoc />
public partial class AddAccessElevations : Migration
{
    /// <summary>
    /// Gives every role that administers Demand Management the permission that now covers setting it up: desks,
    /// channels, tags and imports.
    /// </summary>
    public const string GrantDemandManagementSetupSql = """
        INSERT INTO [Identity].[RoleClaims] ([RoleId], [ClaimType], [ClaimValue], [Created], [CreatedBy])
        SELECT DISTINCT old.[RoleId], 'permission', 'Permissions.DemandManagement.Manage', SYSUTCDATETIME(), 'AddAccessElevations'
        FROM [Identity].[RoleClaims] old
        WHERE old.[ClaimType] = 'permission'
          AND old.[ClaimValue] = 'Permissions.IntakeRequests.Administer'
          AND NOT EXISTS (
              SELECT 1 FROM [Identity].[RoleClaims] held
              WHERE held.[RoleId] = old.[RoleId]
                AND held.[ClaimType] = 'permission'
                AND held.[ClaimValue] = 'Permissions.DemandManagement.Manage');
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(GrantDemandManagementSetupSql);

        migrationBuilder.CreateTable(
            name: "AccessElevations",
            schema: "Identity",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                Areas = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                EndsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccessElevations", x => x.UserId);
                table.ForeignKey(
                    name: "FK_AccessElevations_Users_UserId",
                    column: x => x.UserId,
                    principalSchema: "Identity",
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AccessElevations_EndsAt",
            schema: "Identity",
            table: "AccessElevations",
            column: "EndsAt");
    }

    /// <inheritdoc />
    /// <remarks>The granted permission stays: an earlier version ignores it.</remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AccessElevations",
            schema: "Identity");
    }
}
