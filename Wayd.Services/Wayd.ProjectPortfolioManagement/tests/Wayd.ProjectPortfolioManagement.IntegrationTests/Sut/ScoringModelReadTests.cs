using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Scoring.ScoringModels.Queries;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Scoring;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.Common.Domain.Tests.Data;
using Wayd.ProjectPortfolioManagement.Application.Portfolios.Ranking.Queries;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Runs the scoring model reads against SQL Server: the list, a single model, its activity and a portfolio's
/// ranking board. Each presents a family through one of its versions and derives the family's state from both, in
/// projections an in-memory fake runs as LINQ to Objects and so cannot prove translate.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class ScoringModelReadTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    private sealed record Seeded(ScoringModel Proposed, ScoringModel Active, ScoringModel Archived, Guid PortfolioId);

    [Fact]
    public async Task GetScoringModels_PresentsEachFamilyThroughItsVersion_WithTheFamilysState()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeded = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetScoringModelsQueryHandler(context).Handle(new GetScoringModelsQuery(), ct);

        // Assert
        result.Select(m => (m.Id, m.Key, m.VersionId, m.Version, m.State.Id)).Should().Equal(
            Row(seeded.Proposed, ScoringModelState.Proposed),
            Row(seeded.Active, ScoringModelState.Active),
            Row(seeded.Archived, ScoringModelState.Archived));
    }

    [Theory]
    [InlineData(ScoringModelState.Proposed)]
    [InlineData(ScoringModelState.Active)]
    [InlineData(ScoringModelState.Archived)]
    public async Task GetScoringModels_FilteredByState_ReturnsOnlyTheFamilyInIt(ScoringModelState state)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeded = await Seed(ct);
        var expected = state switch
        {
            ScoringModelState.Proposed => seeded.Proposed,
            ScoringModelState.Active => seeded.Active,
            _ => seeded.Archived,
        };
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetScoringModelsQueryHandler(context).Handle(new GetScoringModelsQuery(state), ct);

        // Assert
        result.Should().ContainSingle().Which.Id.Should().Be(expected.FamilyId);
    }

    [Fact]
    public async Task GetScoringModel_ByIdOrKey_ReturnsTheFamilyWithItsVersionsDefinition()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeded = await Seed(ct);
        await using var context = _fixture.CreateContext();
        var handler = new GetScoringModelQueryHandler(context);

        // Act
        var byId = await handler.Handle(new GetScoringModelQuery(seeded.Archived.FamilyId), ct);
        var byKey = await handler.Handle(new GetScoringModelQuery(seeded.Archived.Family!.Key), ct);

        // Assert
        byId.Should().NotBeNull();
        byId!.Id.Should().Be(seeded.Archived.FamilyId);
        byId.VersionId.Should().Be(seeded.Archived.Id);
        byId.State.Id.Should().Be((int)ScoringModelState.Archived);
        byId.VersionState.Id.Should().Be((int)ScoringModelVersionState.Active);
        byId.Criteria.Should().HaveCount(seeded.Archived.Criteria.Count);
        byKey.Should().BeEquivalentTo(byId);
    }

    [Fact]
    public async Task GetScoringModelActivities_ReadsTheFamilysAndItsVersionsEntriesAsItsOwn()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetPpmData(ct);
        var family = ScoringModelFamily.Create($"Atlas model {Guid.NewGuid():N}", "Read with its version.", EventActor.System,
            SqlServerDbContextFixture.FixedNow);
        await using (var arrange = _fixture.CreateContext())
        {
            arrange.ScoringModelFamilies.Add(family);
            await arrange.SaveChangesAsync(ct);
        }
        var version = family.Versions.Single();
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetScoringModelActivitiesQueryHandler(context, new ActivityLogReader(context, context))
            .Handle(new GetScoringModelActivitiesQuery(family.Key, new PageRequest()), ct);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Select(e => (e.AggregateId, e.EventType)).Should().BeEquivalentTo(
            [(family.Id, nameof(ScoringModelFamilyCreatedEvent)), (version.Id, nameof(ScoringModelCreatedEventV2))]);
        result.Value.Items.Should().OnlyContain(e => !e.IsRelated, "a version's history is part of its model's");
    }

    [Fact]
    public async Task GetPortfolioRankingScoreboard_WithAnArchivedModel_PresentsItsCurrentVersion()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeded = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetPortfolioRankingScoreboardQueryHandler(context)
            .Handle(new GetPortfolioRankingScoreboardQuery(seeded.PortfolioId), ct);

        // Assert
        result.Should().NotBeNull();
        result!.ScoringModel.Should().NotBeNull("an archived model still scores the portfolios it was assigned to");
        result.ScoringModel!.Id.Should().Be(seeded.Archived.FamilyId);
        result.ScoringModel.VersionId.Should().Be(seeded.Archived.Id);
        result.ScoringModel.State.Id.Should().Be((int)ScoringModelState.Archived);
        result.Projects.Should().BeEmpty();
    }

    private static (Guid, int, Guid, int, int) Row(ScoringModel version, ScoringModelState state) =>
        (version.FamilyId, version.Family!.Key, version.Id, version.Version, (int)state);

    /// <summary>
    /// A family in each state, created in key order, and a portfolio assigned the archived one before it was archived.
    /// </summary>
    private async Task<Seeded> Seed(CancellationToken ct)
    {
        await _fixture.ResetPpmData(ct);
        await using var context = _fixture.CreateContext();

        // Key is an identity column, so the faker leaves it for SQL Server to assign; one save each keeps them in order.
        var proposed = new ScoringModelFaker().AsUnsaved().AsProposedWsjf();
        var active = new ScoringModelFaker().AsUnsaved().AsActiveWsjf();
        var archived = new ScoringModelFaker().AsUnsaved().AsActiveWsjf();
        foreach (var version in new[] { proposed, active, archived })
        {
            context.ScoringModelFamilies.Add(version.Family!);
            await context.SaveChangesAsync(ct);
        }

        var portfolio = ProjectPortfolio.Create(
            "Delivery", "Delivery portfolio", null, EventActor.System, SqlServerDbContextFixture.FixedNow);
        portfolio.Activate(PpmActor.System, SqlServerDbContextFixture.FixedNow.InUtc().Date, SqlServerDbContextFixture.FixedNow);
        portfolio.AssignScoringModel(archived.Family!, PpmActor.System, SqlServerDbContextFixture.FixedNow).IsSuccess.Should().BeTrue();
        archived.Family!.Archive(EventActor.System, SqlServerDbContextFixture.FixedNow).IsSuccess.Should().BeTrue();
        context.Portfolios.Add(portfolio);
        await context.SaveChangesAsync(ct);

        return new Seeded(proposed, active, archived, portfolio.Id);
    }
}
