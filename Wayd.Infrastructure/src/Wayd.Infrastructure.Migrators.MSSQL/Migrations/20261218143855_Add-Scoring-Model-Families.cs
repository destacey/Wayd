using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wayd.Infrastructure.Migrators.MSSQL.Migrations;

/// <summary>
/// Makes every scoring model version 1 of its own new family (#1751).
/// </summary>
/// <remarks>
/// <para>
/// Each family takes its model's id, key, name, description and creation audit, so a portfolio's or desk's
/// reference — and every id already stored in their scoring-model events — now names the family without being
/// rewritten; only the foreign key moves. A Proposed model becomes an Active family with a Proposed version 1, an
/// Active model an Active family with an Active version 1, and an Archived model an Archived family whose version 1
/// stays Active, since it is still the version its portfolios and desks score with. Score rows are untouched; each
/// is recorded as taken with version 1.
/// </para>
/// <para>
/// Backfill-Scoring-Model-Family-Baseline-Activity records each family's baseline, which names its version 1.
/// </para>
/// </remarks>
public partial class _20261218143855_AddScoringModelFamilies : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ScoringModelFamilies",
            schema: "App",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Key = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Description = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                State = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                SystemCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemCreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                SystemLastModified = table.Column<DateTime>(type: "datetime2", nullable: false),
                SystemLastModifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScoringModelFamilies", x => x.Id);
                table.UniqueConstraint("AK_ScoringModelFamilies_Key", x => x.Key);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ScoringModelFamilies_State",
            schema: "App",
            table: "ScoringModelFamilies",
            column: "State");

        // IDENTITY_INSERT so each family keeps its model's key; the identity then carries on above the highest one.
        migrationBuilder.Sql("""
            SET IDENTITY_INSERT [App].[ScoringModelFamilies] ON;

            INSERT INTO [App].[ScoringModelFamilies]
                ([Id], [Key], [Name], [Description], [State], [SystemCreated], [SystemCreatedBy], [SystemLastModified], [SystemLastModifiedBy])
            SELECT m.[Id], m.[Key], m.[Name], m.[Description],
                CASE WHEN m.[State] = 'Archived' THEN 'Archived' ELSE 'Active' END,
                m.[SystemCreated], m.[SystemCreatedBy], m.[SystemLastModified], m.[SystemLastModifiedBy]
            FROM [App].[ScoringModels] m;

            SET IDENTITY_INSERT [App].[ScoringModelFamilies] OFF;
            """);

        migrationBuilder.AddColumn<Guid>(
            name: "FamilyId",
            schema: "App",
            table: "ScoringModels",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Version",
            schema: "App",
            table: "ScoringModels",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<string>(
            name: "ChangeNote",
            schema: "App",
            table: "ScoringModels",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: true);

        // Archiving moved to the family, so an archived model's version 1 is Active again: it is still the version
        // the family's portfolios and desks score with.
        migrationBuilder.Sql("""
            UPDATE [App].[ScoringModels]
            SET [FamilyId] = [Id],
                [State] = CASE WHEN [State] = 'Archived' THEN 'Active' ELSE [State] END;
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "FamilyId",
            schema: "App",
            table: "ScoringModels",
            type: "uniqueidentifier",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier",
            oldNullable: true);

        migrationBuilder.DropColumn(
            name: "Description",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.DropColumn(
            name: "Name",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.CreateIndex(
            name: "IX_ScoringModels_FamilyId_Active",
            schema: "App",
            table: "ScoringModels",
            column: "FamilyId",
            unique: true,
            filter: "[State] = 'Active'");

        migrationBuilder.CreateIndex(
            name: "IX_ScoringModels_FamilyId_Proposed",
            schema: "App",
            table: "ScoringModels",
            column: "FamilyId",
            unique: true,
            filter: "[State] = 'Proposed'");

        migrationBuilder.CreateIndex(
            name: "IX_ScoringModels_FamilyId_Version",
            schema: "App",
            table: "ScoringModels",
            columns: new[] { "FamilyId", "Version" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_ScoringModels_ScoringModelFamilies_FamilyId",
            schema: "App",
            table: "ScoringModels",
            column: "FamilyId",
            principalSchema: "App",
            principalTable: "ScoringModelFamilies",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        // The values already name the families, which took their models' ids: only the column and its key move.
        migrationBuilder.DropForeignKey(
            name: "FK_Portfolios_ScoringModels_ScoringModelId",
            schema: "Ppm",
            table: "Portfolios");

        migrationBuilder.DropForeignKey(
            name: "FK_IntakeDesks_ScoringModels_ScoringModelId",
            schema: "DemandManagement",
            table: "IntakeDesks");

        migrationBuilder.RenameColumn(
            name: "ScoringModelId",
            schema: "Ppm",
            table: "Portfolios",
            newName: "ScoringModelFamilyId");

        migrationBuilder.RenameIndex(
            name: "IX_Portfolios_ScoringModelId",
            schema: "Ppm",
            table: "Portfolios",
            newName: "IX_Portfolios_ScoringModelFamilyId");

        migrationBuilder.RenameColumn(
            name: "ScoringModelId",
            schema: "DemandManagement",
            table: "IntakeDesks",
            newName: "ScoringModelFamilyId");

        migrationBuilder.RenameIndex(
            name: "IX_IntakeDesks_ScoringModelId",
            schema: "DemandManagement",
            table: "IntakeDesks",
            newName: "IX_IntakeDesks_ScoringModelFamilyId");

        migrationBuilder.AddForeignKey(
            name: "FK_Portfolios_ScoringModelFamilies_ScoringModelFamilyId",
            schema: "Ppm",
            table: "Portfolios",
            column: "ScoringModelFamilyId",
            principalSchema: "App",
            principalTable: "ScoringModelFamilies",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_IntakeDesks_ScoringModelFamilies_ScoringModelFamilyId",
            schema: "DemandManagement",
            table: "IntakeDesks",
            column: "ScoringModelFamilyId",
            principalSchema: "App",
            principalTable: "ScoringModelFamilies",
            principalColumn: "Id");

        // Every score recorded so far was taken with what is now its model's version 1.
        migrationBuilder.AddColumn<int>(
            name: "ScoringModelVersion",
            schema: "Ppm",
            table: "ProjectScores",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<int>(
            name: "ScoringModelVersion",
            schema: "DemandManagement",
            table: "IntakeRequestScores",
            type: "int",
            nullable: false,
            defaultValue: 1);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Puts each family's name, description and archived state back on its only version, and points each
    /// portfolio and desk at that version. A family with a second version cannot be undone without losing it, so
    /// Down stops instead.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [App].[ScoringModels] GROUP BY [FamilyId] HAVING COUNT(*) > 1)
                THROW 51000, 'Add-Scoring-Model-Families cannot be undone: a scoring model has more than one version. Delete the extra versions first.', 1;
            """);

        migrationBuilder.DropColumn(
            name: "ScoringModelVersion",
            schema: "Ppm",
            table: "ProjectScores");

        migrationBuilder.DropColumn(
            name: "ScoringModelVersion",
            schema: "DemandManagement",
            table: "IntakeRequestScores");

        migrationBuilder.DropForeignKey(
            name: "FK_Portfolios_ScoringModelFamilies_ScoringModelFamilyId",
            schema: "Ppm",
            table: "Portfolios");

        migrationBuilder.DropForeignKey(
            name: "FK_IntakeDesks_ScoringModelFamilies_ScoringModelFamilyId",
            schema: "DemandManagement",
            table: "IntakeDesks");

        migrationBuilder.RenameColumn(
            name: "ScoringModelFamilyId",
            schema: "Ppm",
            table: "Portfolios",
            newName: "ScoringModelId");

        migrationBuilder.RenameIndex(
            name: "IX_Portfolios_ScoringModelFamilyId",
            schema: "Ppm",
            table: "Portfolios",
            newName: "IX_Portfolios_ScoringModelId");

        migrationBuilder.RenameColumn(
            name: "ScoringModelFamilyId",
            schema: "DemandManagement",
            table: "IntakeDesks",
            newName: "ScoringModelId");

        migrationBuilder.RenameIndex(
            name: "IX_IntakeDesks_ScoringModelFamilyId",
            schema: "DemandManagement",
            table: "IntakeDesks",
            newName: "IX_IntakeDesks_ScoringModelId");

        // A family created after Up has an id of its own, so its portfolios and desks move to its version's.
        migrationBuilder.Sql("""
            UPDATE p SET p.[ScoringModelId] = v.[Id]
            FROM [Ppm].[Portfolios] p
            INNER JOIN [App].[ScoringModels] v ON v.[FamilyId] = p.[ScoringModelId]
            WHERE v.[Id] <> p.[ScoringModelId];

            UPDATE d SET d.[ScoringModelId] = v.[Id]
            FROM [DemandManagement].[IntakeDesks] d
            INNER JOIN [App].[ScoringModels] v ON v.[FamilyId] = d.[ScoringModelId]
            WHERE v.[Id] <> d.[ScoringModelId];
            """);

        // A score records its family's key; once the family is gone that key must be its version's again, or it
        // names another model or none.
        migrationBuilder.Sql("""
            UPDATE s SET s.[ScoringModelKey] = v.[Key]
            FROM [Ppm].[ProjectScores] s
            INNER JOIN [App].[ScoringModels] v ON v.[Id] = s.[ScoringModelId]
            WHERE s.[ScoringModelKey] <> v.[Key];

            UPDATE s SET s.[ScoringModelKey] = v.[Key]
            FROM [DemandManagement].[IntakeRequestScores] s
            INNER JOIN [App].[ScoringModels] v ON v.[Id] = s.[ScoringModelId]
            WHERE s.[ScoringModelKey] <> v.[Key];
            """);

        migrationBuilder.AddColumn<string>(
            name: "Name",
            schema: "App",
            table: "ScoringModels",
            type: "nvarchar(128)",
            maxLength: 128,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Description",
            schema: "App",
            table: "ScoringModels",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE v
            SET v.[Name] = f.[Name],
                v.[Description] = f.[Description],
                v.[State] = CASE WHEN f.[State] = 'Archived' THEN 'Archived' ELSE v.[State] END
            FROM [App].[ScoringModels] v
            INNER JOIN [App].[ScoringModelFamilies] f ON f.[Id] = v.[FamilyId];
            """);

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            schema: "App",
            table: "ScoringModels",
            type: "nvarchar(128)",
            maxLength: 128,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(128)",
            oldMaxLength: 128,
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            schema: "App",
            table: "ScoringModels",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(1024)",
            oldMaxLength: 1024,
            oldNullable: true);

        migrationBuilder.DropForeignKey(
            name: "FK_ScoringModels_ScoringModelFamilies_FamilyId",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.DropIndex(
            name: "IX_ScoringModels_FamilyId_Active",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.DropIndex(
            name: "IX_ScoringModels_FamilyId_Proposed",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.DropIndex(
            name: "IX_ScoringModels_FamilyId_Version",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.DropColumn(
            name: "ChangeNote",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.DropColumn(
            name: "FamilyId",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.DropColumn(
            name: "Version",
            schema: "App",
            table: "ScoringModels");

        migrationBuilder.DropTable(
            name: "ScoringModelFamilies",
            schema: "App");

        migrationBuilder.AddForeignKey(
            name: "FK_Portfolios_ScoringModels_ScoringModelId",
            schema: "Ppm",
            table: "Portfolios",
            column: "ScoringModelId",
            principalSchema: "App",
            principalTable: "ScoringModels",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_IntakeDesks_ScoringModels_ScoringModelId",
            schema: "DemandManagement",
            table: "IntakeDesks",
            column: "ScoringModelId",
            principalSchema: "App",
            principalTable: "ScoringModels",
            principalColumn: "Id");
    }
}
