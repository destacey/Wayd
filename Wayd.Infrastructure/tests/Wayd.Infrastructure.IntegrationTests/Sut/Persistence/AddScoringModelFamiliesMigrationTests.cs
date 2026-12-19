using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves the Add-Scoring-Model-Families migration makes each scoring model version 1 of a family that keeps its id,
/// key, name and description, moves archiving onto the family, and leaves portfolios and desks pointing at it — and
/// that its Down puts the old shape back.
/// </summary>
/// <remarks>
/// The migration is hand-ordered over a schema the current model no longer has, so it runs against a database of its
/// own, migrated only as far as the migration before it.
/// </remarks>
public sealed class AddScoringModelFamiliesMigrationTests(SqlServerMigrationFixture fixture) : IClassFixture<SqlServerMigrationFixture>
{
    private const string Previous = "20261213160029_Add-Kpi-Sampling";
    private const string Target = "20261218143855_Add-Scoring-Model-Families";

    private readonly SqlServerMigrationFixture _fixture = fixture;

    [Fact]
    public async Task UpThenDown_MakesEachModelAFamily_ThenRestoresThem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await _fixture.MigratedTo(Previous, ct);

        await using var context = _fixture.CreateContext(connectionString);
        var migrator = context.GetService<IMigrator>();

        var (proposed, active, archived) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (portfolio, desk) = (Guid.NewGuid(), Guid.NewGuid());
        await Execute(context, $"""
            INSERT INTO [App].[ScoringModels] ([Id], [Name], [Description], [State], [SystemCreated], [SystemLastModified])
            VALUES ('{proposed}', N'Draft', N'Being built.', 'Proposed', '2026-01-01', '2026-01-01'),
                   ('{active}', N'WSJF', N'Weighted "shortest" job first.', 'Active', '2026-01-02', '2026-01-02'),
                   ('{archived}', N'Legacy', N'Retired.', 'Archived', '2026-01-03', '2026-01-03');
            INSERT INTO [Ppm].[Portfolios] ([Id], [Name], [Description], [Status], [ScoringModelId], [SystemCreated], [SystemLastModified])
            VALUES ('{portfolio}', N'Digital', N'Digital portfolio', 'Active', '{archived}', '2026-01-04', '2026-01-04');
            INSERT INTO [DemandManagement].[IntakeDesks] ([Id], [Name], [Description], [Visibility], [IsOpen], [IsRequesterSelectable],
                [AllowsFreeTags], [OffersAllChannels], [OffersAllTagCategories], [RequesterMayAddParticipants], [Revision],
                [ScoringModelId], [SystemCreated], [SystemLastModified])
            VALUES ('{desk}', N'Intake', N'Front door', 'Open', 1, 1, 1, 1, 1, 1, 0, '{active}', '2026-01-05', '2026-01-05');
            """, ct);
        var keys = (await Rows(context, "SELECT [Id], [Key] FROM [App].[ScoringModels];", ct))
            .ToDictionary(r => (Guid)r[0], r => (int)r[1]);

        // Act
        await migrator.MigrateAsync(Target, ct);

        // Assert
        var families = (await Rows(context, "SELECT [Id], [Key], [Name], [Description], [State] FROM [App].[ScoringModelFamilies];", ct))
            .ToDictionary(r => (Guid)r[0], r => ((int)r[1], (string)r[2], (string)r[3], (string)r[4]));
        families.Should().BeEquivalentTo(new Dictionary<Guid, (int, string, string, string)>
        {
            [proposed] = (keys[proposed], "Draft", "Being built.", "Active"),
            [active] = (keys[active], "WSJF", "Weighted \"shortest\" job first.", "Active"),
            [archived] = (keys[archived], "Legacy", "Retired.", "Archived"),
        });

        var versions = (await Rows(context, "SELECT [Id], [FamilyId], [Version], [State], [ChangeNote] FROM [App].[ScoringModels];", ct))
            .ToDictionary(r => (Guid)r[0], r => ((Guid)r[1], (int)r[2], (string)r[3], r[4] as string));
        versions.Should().BeEquivalentTo(new Dictionary<Guid, (Guid, int, string, string?)>
        {
            [proposed] = (proposed, 1, "Proposed", null),
            [active] = (active, 1, "Active", null),
            [archived] = (archived, 1, "Active", null),
        }, "an archived model's version is still the one its portfolios and desks score with");

        (await Scalar<Guid>(context, $"SELECT [ScoringModelFamilyId] FROM [Ppm].[Portfolios] WHERE [Id] = '{portfolio}';", ct))
            .Should().Be(archived);
        (await Scalar<Guid>(context, $"SELECT [ScoringModelFamilyId] FROM [DemandManagement].[IntakeDesks] WHERE [Id] = '{desk}';", ct))
            .Should().Be(active);

        // The rest of the way, so EF reads the rows through the current model.
        await migrator.MigrateAsync(cancellationToken: ct);
        Guid laterVersionId;
        await using (var read = _fixture.CreateContext(connectionString))
        {
            var family = await read.ScoringModelFamilies.AsNoTracking().Include(f => f.Versions)
                .SingleAsync(f => f.Id == archived, ct);
            family.ModelState.Should().Be(ScoringModelState.Archived);
            family.CurrentVersion!.Id.Should().Be(archived);

            var assignable = await read.ScoringModelFamilies.AsNoTracking()
                .Where(Wayd.Common.Domain.Scoring.ScoringModelFamily.Assignable).Select(f => f.Id).ToListAsync(ct);
            assignable.Should().Contain(active).And.NotContain(proposed).And.NotContain(archived);

            // A family made after Up has an id and key of its own, which Down has to point its portfolio and
            // scores back from; the reseed keeps its key from matching its version's by chance.
            await Execute(read, "DBCC CHECKIDENT ('[App].[ScoringModelFamilies]', RESEED, 100);", ct);
            var later = Wayd.Common.Domain.Scoring.ScoringModelFamily.Create("Later", "Made after Up.",
                Wayd.Common.Domain.Events.EventActor.System, NodaTime.Instant.FromUtc(2026, 2, 1, 0, 0));
            read.ScoringModelFamilies.Add(later);
            await read.SaveChangesAsync(ct);
            await Execute(read, $"UPDATE [Ppm].[Portfolios] SET [ScoringModelFamilyId] = '{later.Id}' WHERE [Id] = '{portfolio}';", ct);
            laterVersionId = later.Versions.Single().Id;

            // The scores' own records are beside the point, so their foreign keys are not checked.
            await Execute(read, $"""
                ALTER TABLE [Ppm].[ProjectScores] NOCHECK CONSTRAINT ALL;
                ALTER TABLE [DemandManagement].[IntakeRequestScores] NOCHECK CONSTRAINT ALL;
                INSERT INTO [Ppm].[ProjectScores] ([Id], [ProjectId], [Sequence], [PrimaryValue], [ScoredById], [ScoredOn],
                    [ScoringModelId], [ScoringModelKey], [ScoringModelName], [ScoringModelVersion], [SystemCreated], [SystemLastModified])
                VALUES ('{Guid.NewGuid()}', '{Guid.NewGuid()}', 1, 5, '{Guid.NewGuid()}', '2026-02-02', '{laterVersionId}', {later.Key},
                    N'Later', 1, '2026-02-02', '2026-02-02');
                INSERT INTO [DemandManagement].[IntakeRequestScores] ([Id], [RequestId], [Sequence], [PrimaryValue], [ScoredById], [ScoredOn],
                    [ScoringModelId], [ScoringModelKey], [ScoringModelName], [ScoringModelVersion], [SystemCreated], [SystemLastModified])
                VALUES ('{Guid.NewGuid()}', '{Guid.NewGuid()}', 1, 5, '{Guid.NewGuid()}', '2026-02-02', '{laterVersionId}', {later.Key},
                    N'Later', 1, '2026-02-02', '2026-02-02');
                """, ct);
        }

        await migrator.MigrateAsync(Previous, ct);

        var restored = (await Rows(context, "SELECT [Id], [Key], [Name], [Description], [State] FROM [App].[ScoringModels];", ct))
            .ToDictionary(r => (Guid)r[0], r => ((int)r[1], (string)r[2], (string)r[3], (string)r[4]));
        restored[proposed].Should().Be((keys[proposed], "Draft", "Being built.", "Proposed"));
        restored[active].Should().Be((keys[active], "WSJF", "Weighted \"shortest\" job first.", "Active"));
        restored[archived].Should().Be((keys[archived], "Legacy", "Retired.", "Archived"));
        restored[laterVersionId].Item2.Should().Be("Later");

        (await Scalar<Guid>(context, $"SELECT [ScoringModelId] FROM [Ppm].[Portfolios] WHERE [Id] = '{portfolio}';", ct))
            .Should().Be(laterVersionId);
        (await Scalar<Guid>(context, $"SELECT [ScoringModelId] FROM [DemandManagement].[IntakeDesks] WHERE [Id] = '{desk}';", ct))
            .Should().Be(active);

        var laterVersionKey = restored[laterVersionId].Item1;
        (await Scalar<int>(context, $"SELECT [ScoringModelKey] FROM [Ppm].[ProjectScores] WHERE [ScoringModelId] = '{laterVersionId}';", ct))
            .Should().Be(laterVersionKey, "a score names its model by the version's key once families are gone");
        (await Scalar<int>(context, $"SELECT [ScoringModelKey] FROM [DemandManagement].[IntakeRequestScores] WHERE [ScoringModelId] = '{laterVersionId}';", ct))
            .Should().Be(laterVersionKey, "a score names its model by the version's key once families are gone");
    }

    [Fact]
    public async Task Down_WithAFamilyOfTwoVersions_StopsTheRollback()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await _fixture.MigratedTo(Previous, ct);

        await using var context = _fixture.CreateContext(connectionString);
        var migrator = context.GetService<IMigrator>();
        var model = Guid.NewGuid();
        await Execute(context, $"""
            INSERT INTO [App].[ScoringModels] ([Id], [Name], [Description], [State], [SystemCreated], [SystemLastModified])
            VALUES ('{model}', N'WSJF', N'Weighted shortest job first.', 'Active', '2026-01-01', '2026-01-01');
            """, ct);
        await migrator.MigrateAsync(Target, ct);
        await Execute(context, $"""
            INSERT INTO [App].[ScoringModels] ([Id], [FamilyId], [Version], [State], [SystemCreated], [SystemLastModified])
            VALUES ('{Guid.NewGuid()}', '{model}', 2, 'Proposed', '2026-01-02', '2026-01-02');
            """, ct);

        // Act
        var act = () => migrator.MigrateAsync(Previous, ct);

        // Assert
        (await act.Should().ThrowAsync<SqlException>()).Which.Message.Should().Contain("more than one version");
        (await Scalar<int>(context, "SELECT COUNT(*) FROM sys.tables WHERE name = 'ScoringModelFamilies';", ct))
            .Should().Be(1, "the rollback stops before it changes anything");
    }

    private static async Task<DbConnection> Open(WaydDbContext context, CancellationToken ct)
    {
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync(ct);
        return connection;
    }

    private static async Task Execute(WaydDbContext context, string sql, CancellationToken ct)
    {
        var connection = await Open(context, ct);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<T> Scalar<T>(WaydDbContext context, string sql, CancellationToken ct)
    {
        var connection = await Open(context, ct);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (T)(await command.ExecuteScalarAsync(ct))!;
    }

    private static async Task<List<object[]>> Rows(WaydDbContext context, string sql, CancellationToken ct)
    {
        var connection = await Open(context, ct);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<object[]>();
        while (await reader.ReadAsync(ct))
        {
            var row = new object[reader.FieldCount];
            reader.GetValues(row);
            rows.Add(row);
        }
        return rows;
    }
}
