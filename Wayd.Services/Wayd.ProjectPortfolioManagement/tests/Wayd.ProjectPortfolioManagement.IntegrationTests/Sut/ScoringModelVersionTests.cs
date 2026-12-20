using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Scoring.ScoringModels;
using Wayd.Common.Application.Scoring.ScoringModels.Commands;
using Wayd.Common.Application.Scoring.ScoringModels.Queries;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Common.Models;
using Mapster;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.ProjectPortfolioManagement.Application.Portfolios.Ranking.Queries;
using Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Scoring model versions against SQL Server: a new version copied and saved, activated over the current one in a
/// single save under the indexes that allow one current version and one draft per model, read back, deleted, and
/// refused when another change to the model landed first. A fake context checks none of these.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class ScoringModelVersionTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    private static readonly Mock<ICurrentUser> CurrentUser = new();

    private static IDateTimeProvider Clock()
    {
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(d => d.Now).Returns(SqlServerDbContextFixture.FixedNow);
        return clock.Object;
    }

    private static CreateScoringModelVersionCommandHandler CreateVersionHandler(WaydDbContext context) =>
        new(context, CurrentUser.Object, Clock(), NullLogger<CreateScoringModelVersionCommandHandler>.Instance);

    private static ActivateScoringModelCommandHandler ActivateHandler(WaydDbContext context) =>
        new(context, CurrentUser.Object, Clock(), NullLogger<ActivateScoringModelCommandHandler>.Instance);

    private static DeleteScoringModelVersionCommandHandler DeleteVersionHandler(WaydDbContext context) =>
        new(context, CurrentUser.Object, Clock(), NullLogger<DeleteScoringModelVersionCommandHandler>.Instance);

    // An active model rated by free numbers, so a score needs no scale levels.
    private async Task<ScoringModel> SeedActiveModel(CancellationToken ct)
    {
        await _fixture.ResetPpmData(ct);
        var current = new ScoringModelFaker().AsUnsaved().AsActiveWith(
            [],
            [("Business Value", "BV", null, null), ("Job Size", "JS", null, null)],
            [("Score", "S", "BV / JS", true)]);
        await using var context = _fixture.CreateContext();
        context.ScoringModelFamilies.Add(current.Family!);
        await context.SaveChangesAsync(ct);
        return current;
    }

    private async Task<Guid> CreateVersion(Guid familyId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var created = await CreateVersionHandler(context).Handle(new CreateScoringModelVersionCommand(familyId, "Revised"), ct);
        created.IsSuccess.Should().BeTrue(created.IsFailure ? created.Error : null);
        return created.Value;
    }

    private async Task Activate(Guid versionId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var activated = await ActivateHandler(context).Handle(new ActivateScoringModelCommand(versionId), ct);
        activated.IsSuccess.Should().BeTrue(activated.IsFailure ? activated.Error : null);
    }

    [Fact]
    public async Task CreateVersion_SavesACopyOfTheCurrentVersionAsTheNextDraft()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var current = await SeedActiveModel(ct);

        // Act
        var draftId = await CreateVersion(current.FamilyId, ct);

        // Assert
        await using var context = _fixture.CreateContext();
        var draft = await context.ScoringModels.AsNoTracking()
            .Include(v => v.Criteria).Include(v => v.Outputs)
            .SingleAsync(v => v.Id == draftId, ct);
        draft.Version.Should().Be(2);
        draft.State.Should().Be(ScoringModelVersionState.Proposed);
        draft.ChangeNote.Should().Be("Revised");
        draft.Criteria.OrderBy(c => c.Order).Select(c => c.Token).Should().Equal("BV", "JS");
        draft.Outputs.Should().ContainSingle().Which.Formula.Should().Be("BV / JS");
    }

    [Fact]
    public async Task Activate_ReplacesTheCurrentVersionInOneSave()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var current = await SeedActiveModel(ct);
        var draftId = await CreateVersion(current.FamilyId, ct);

        // Act
        await Activate(draftId, ct);

        // Assert
        await using var context = _fixture.CreateContext();
        var states = await context.ScoringModels.AsNoTracking()
            .Where(v => v.FamilyId == current.FamilyId)
            .OrderBy(v => v.Version)
            .Select(v => v.State)
            .ToListAsync(ct);
        states.Should().Equal(ScoringModelVersionState.Superseded, ScoringModelVersionState.Active);
    }

    [Fact]
    public async Task GetScoringModelVersions_ListsEveryVersionNewestFirst()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var current = await SeedActiveModel(ct);
        var draftId = await CreateVersion(current.FamilyId, ct);
        await Activate(draftId, ct);
        await using var context = _fixture.CreateContext();

        // Act
        var versions = await new GetScoringModelVersionsQueryHandler(context)
            .Handle(new GetScoringModelVersionsQuery(current.Family!.Key), ct);

        // Assert
        versions.Should().NotBeNull();
        versions!.Select(v => (v.Id, v.Version, v.State.Id, v.ChangeNote, v.CriterionCount, v.OutputCount)).Should().Equal(
            (draftId, 2, (int)ScoringModelVersionState.Active, "Revised", 2, 1),
            (current.Id, 1, (int)ScoringModelVersionState.Superseded, (string?)null, 2, 1));
    }

    [Fact]
    public async Task GetScoringModelVersions_ReturnsNull_ForAnUnknownModel()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await SeedActiveModel(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var versions = await new GetScoringModelVersionsQueryHandler(context)
            .Handle(new GetScoringModelVersionsQuery(Guid.NewGuid()), ct);

        // Assert
        versions.Should().BeNull();
    }

    [Fact]
    public async Task GetScoringModelVersion_ReadsASupersededVersionWithItsModelsIdentity()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var current = await SeedActiveModel(ct);
        await Activate(await CreateVersion(current.FamilyId, ct), ct);
        await using var context = _fixture.CreateContext();

        // Act
        var version = await new GetScoringModelVersionQueryHandler(context)
            .Handle(new GetScoringModelVersionQuery(current.Id), ct);

        // Assert
        version.Should().NotBeNull();
        version!.Id.Should().Be(current.FamilyId);
        version.VersionId.Should().Be(current.Id);
        version.Version.Should().Be(1);
        version.VersionState.Id.Should().Be((int)ScoringModelVersionState.Superseded);
        version.State.Id.Should().Be((int)ScoringModelState.Active, "the model has a current version, just not this one");
        version.Criteria.Select(c => c.Token).Should().Equal("BV", "JS");
    }

    [Fact]
    public async Task DeleteVersion_RemovesTheDraftAndItsContents()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var current = await SeedActiveModel(ct);
        var draftId = await CreateVersion(current.FamilyId, ct);

        // Act
        await using (var context = _fixture.CreateContext())
        {
            var deleted = await DeleteVersionHandler(context).Handle(new DeleteScoringModelVersionCommand(draftId), ct);
            deleted.IsSuccess.Should().BeTrue(deleted.IsFailure ? deleted.Error : null);
        }

        // Assert
        await using var assert = _fixture.CreateContext();
        (await assert.ScoringModels.Where(v => v.FamilyId == current.FamilyId).Select(v => v.Id).ToListAsync(ct))
            .Should().Equal(current.Id);
        (await assert.Set<ScoringModelCriterion>().CountAsync(c => c.ScoringModelId == draftId, ct)).Should().Be(0);
    }

    [Fact]
    public async Task EditingADraft_IsAConflict_OnceItWasActivatedMeanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var current = await SeedActiveModel(ct);
        var draftId = await CreateVersion(current.FamilyId, ct);
        await using var editor = _fixture.CreateContext();
        var draft = await editor.ScoringModels
            .Include(v => v.Criteria).Include(v => v.Scales).Include(v => v.Outputs)
            .SingleAsync(v => v.Id == draftId, ct);
        await Activate(draftId, ct);

        // Act
        draft.AddCriterion("Strategic Fit", "SF", null, null, null, EventActor.System, SqlServerDbContextFixture.FixedNow)
            .IsSuccess.Should().BeTrue("the editor read the version while it was still a draft");
        var saved = await ScoringModelSaves.Save(editor, ct);

        // Assert
        saved.IsFailure.Should().BeTrue();
        ScoringModelSaves.IsConflict(saved.Error).Should().BeTrue();
        await using var assert = _fixture.CreateContext();
        (await assert.Set<ScoringModelCriterion>().CountAsync(c => c.ScoringModelId == draftId, ct)).Should().Be(2);
    }

    [Fact]
    public async Task ArchivingAModel_IsAConflict_OnceADraftWasCreatedMeanwhile()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var current = await SeedActiveModel(ct);
        await using var archiver = _fixture.CreateContext();
        var family = await archiver.ScoringModelFamilies
            .Include(f => f.Versions)
            .SingleAsync(f => f.Id == current.FamilyId, ct);
        await CreateVersion(current.FamilyId, ct);

        // Act
        family.Archive(EventActor.System, SqlServerDbContextFixture.FixedNow)
            .IsSuccess.Should().BeTrue("the archiver read the model before it had a draft");
        var saved = await ScoringModelSaves.Save(archiver, ct);

        // Assert
        saved.IsFailure.Should().BeTrue();
        ScoringModelSaves.IsConflict(saved.Error).Should().BeTrue();
        await using var assert = _fixture.CreateContext();
        (await assert.ScoringModelFamilies.SingleAsync(f => f.Id == current.FamilyId, ct)).State
            .Should().Be(ScoringModelFamilyState.Active);
    }

    [Fact]
    public async Task GetPortfolioRankingScoreboard_FlagsAScoreFromAnEarlierVersionForARescore()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var current = await SeedActiveModel(ct);
        var now = SqlServerDbContextFixture.FixedNow;
        Guid portfolioId, staleId, freshId;
        PpmActor scorer;
        await using (var context = _fixture.CreateContext())
        {
            // A score records who took it, so the scorer must be an employee.
            var employee = Employee.Create(new PersonName("Ada", null, "Lovelace"), "E1000", hireDate: now,
                new EmailAddress("ada.lovelace@acme.example"), jobTitle: null, department: null, officeLocation: null,
                managerId: null, isActive: true, employeeType: null, EventActor.System, now);
            context.Employees.Add(employee);
            scorer = new PpmActor(employee.Id, IsPpmAdministrator: true, "integration-test-user");

            var category = ExpenditureCategory.Create("Capital", "Capital spend", isCapitalizable: true, requiresDepreciation: true);
            context.ExpenditureCategories.Add(category);
            await context.SaveChangesAsync(ct);

            var family = await context.ScoringModelFamilies.SingleAsync(f => f.Id == current.FamilyId, ct);
            var portfolio = ProjectPortfolio.Create("Delivery", "Delivery portfolio", null, EventActor.System, now);
            context.Portfolios.Add(portfolio);
            await context.SaveChangesAsync(ct);
            portfolio.Activate(PpmActor.System, now.InUtc().Date, now);
            var stale = portfolio.CreateProject("Stale", "Scored before the revision", new ProjectKey("STL"), category.Id,
                null, null, null, null, null, null, now, PpmActor.System).Value;
            var fresh = portfolio.CreateProject("Fresh", "Scored after the revision", new ProjectKey("FRS"), category.Id,
                null, null, null, null, null, null, now, PpmActor.System).Value;
            await context.SaveChangesAsync(ct);
            await context.Entry(family).Collection(f => f.Versions).LoadAsync(ct);
            portfolio.AssignScoringModel(family, PpmActor.System, now).IsSuccess.Should().BeTrue();

            var v1 = await context.ScoringModels.Include(v => v.Criteria).Include(v => v.Outputs).Include(v => v.Scales)
                .SingleAsync(v => v.Id == current.Id, ct);
            stale.RecordScore(v1, Ratings(v1, ("BV", 8m), ("JS", 2m)), null, scorer, ProjectAncestryRoles.None, now)
                .IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
            (portfolioId, staleId, freshId) = (portfolio.Id, stale.Id, fresh.Id);
        }

        var v2Id = await CreateVersion(current.FamilyId, ct);
        await Activate(v2Id, ct);
        await using (var context = _fixture.CreateContext())
        {
            var fresh = await context.Projects.SingleAsync(p => p.Id == freshId, ct);
            var v2 = await context.ScoringModels.Include(v => v.Family).Include(v => v.Criteria).Include(v => v.Outputs).Include(v => v.Scales)
                .SingleAsync(v => v.Id == v2Id, ct);
            fresh.RecordScore(v2, Ratings(v2, ("BV", 5m), ("JS", 1m)), null, scorer, ProjectAncestryRoles.None, now)
                .IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
        }

        await using var query = _fixture.CreateContext();

        // Act
        var result = await new GetPortfolioRankingScoreboardQueryHandler(query)
            .Handle(new GetPortfolioRankingScoreboardQuery(portfolioId), ct);

        // Assert
        result!.ScoringModel!.VersionId.Should().Be(v2Id);
        result.Projects.OrderBy(p => p.ScoringModelVersion)
            .Select(p => (p.ProjectId, p.ScoringModelVersion, p.NeedsRescore, Primary: p.Outputs.Single(o => o.IsPrimary).Value))
            .Should().Equal((staleId, 1, true, 4m), (freshId, 2, false, 5m));
        result.Projects.Single(p => p.ProjectId == staleId).Ratings.Select(r => r.CriterionToken)
            .Should().Equal(result.ScoringModel.Criteria.Select(c => c.Token), "an earlier version's values line up with the current columns by token");

        // The project's own score summary, on its page and in project lists, carries the same flag.
        var details = await query.Projects.Where(p => p.Id == staleId || p.Id == freshId)
            .ProjectToType<ProjectDetailsDto>(ProjectDetailsDto.CreateTypeAdapterConfig(now, null, isPpmAdministrator: true))
            .ToListAsync(ct);
        details.OrderBy(p => p.CurrentScore!.ScoringModelVersion)
            .Select(p => (p.Id, p.CurrentScore!.ScoringModelVersion, p.CurrentScore.NeedsRescore))
            .Should().Equal((staleId, 1, true), (freshId, 2, false));
        var list = await query.Projects.Where(p => p.Id == staleId)
            .ProjectToType<ProjectListDto>(ProjectListDto.CreateTypeAdapterConfig(now, null, isPpmAdministrator: true))
            .SingleAsync(ct);
        (list.CurrentScore!.ScoringModelVersion, list.CurrentScore.NeedsRescore).Should().Be((1, true));
    }

    [Fact]
    public async Task ProjectScoreSummary_FlagsAScoreFromAnotherModelForARescore()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var previous = await SeedActiveModel(ct);
        var now = SqlServerDbContextFixture.FixedNow;
        Guid projectId;
        await using (var context = _fixture.CreateContext())
        {
            var employee = Employee.Create(new PersonName("Ada", null, "Lovelace"), "E1000", hireDate: now,
                new EmailAddress("ada.lovelace@acme.example"), jobTitle: null, department: null, officeLocation: null,
                managerId: null, isActive: true, employeeType: null, EventActor.System, now);
            context.Employees.Add(employee);
            var scorer = new PpmActor(employee.Id, IsPpmAdministrator: true, "integration-test-user");
            var category = ExpenditureCategory.Create("Capital", "Capital spend", isCapitalizable: true, requiresDepreciation: true);
            context.ExpenditureCategories.Add(category);
            var replacement = new ScoringModelFaker().AsUnsaved().AsActiveWith(
                [], [("Value", "V", null, null)], [("Score", "S", "V", true)]);
            context.ScoringModelFamilies.Add(replacement.Family!);
            var portfolio = ProjectPortfolio.Create("Delivery", "Delivery portfolio", null, EventActor.System, now);
            context.Portfolios.Add(portfolio);
            await context.SaveChangesAsync(ct);
            portfolio.Activate(PpmActor.System, now.InUtc().Date, now);
            var project = portfolio.CreateProject("Moved", "Scored under the portfolio's earlier model", new ProjectKey("MVD"),
                category.Id, null, null, null, null, null, null, now, PpmActor.System).Value;
            await context.SaveChangesAsync(ct);

            var previousFamily = await context.ScoringModelFamilies.Include(f => f.Versions)
                .SingleAsync(f => f.Id == previous.FamilyId, ct);
            portfolio.AssignScoringModel(previousFamily, PpmActor.System, now).IsSuccess.Should().BeTrue();
            var v1 = await context.ScoringModels.Include(v => v.Criteria).Include(v => v.Outputs).Include(v => v.Scales)
                .SingleAsync(v => v.Id == previous.Id, ct);
            project.RecordScore(v1, Ratings(v1, ("BV", 8m), ("JS", 2m)), null, scorer, ProjectAncestryRoles.None, now)
                .IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);

            portfolio.AssignScoringModel(replacement.Family!, PpmActor.System, now).IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
            projectId = project.Id;
        }

        await using var query = _fixture.CreateContext();

        // Act
        var details = await query.Projects.Where(p => p.Id == projectId)
            .ProjectToType<ProjectDetailsDto>(ProjectDetailsDto.CreateTypeAdapterConfig(now, null, isPpmAdministrator: true))
            .SingleAsync(ct);
        var list = await query.Projects.Where(p => p.Id == projectId)
            .ProjectToType<ProjectListDto>(ProjectListDto.CreateTypeAdapterConfig(now, null, isPpmAdministrator: true))
            .SingleAsync(ct);

        // Assert
        (details.CurrentScore!.ScoringModelVersion, details.CurrentScore.NeedsRescore).Should().Be(((int?)null, true));
        (list.CurrentScore!.ScoringModelVersion, list.CurrentScore.NeedsRescore).Should().Be(((int?)null, true));
    }

    private static IReadOnlyDictionary<Guid, decimal> Ratings(ScoringModel version, params (string Token, decimal Value)[] values)
    {
        var byToken = values.ToDictionary(v => v.Token, v => v.Value);
        return version.Criteria.ToDictionary(c => c.Id, c => byToken[c.Token]);
    }
}
