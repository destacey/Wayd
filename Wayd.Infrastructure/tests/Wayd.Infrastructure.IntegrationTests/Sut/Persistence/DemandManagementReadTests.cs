using Mapster;
using Mapster.Utils;
using Microsoft.EntityFrameworkCore;
using Moq;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.DemandManagement;
using Wayd.Common.Domain.Enums.ProjectPortfolioManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.DemandManagement;
using Wayd.Common.Domain.Events.Planning.EstimationScales;
using Wayd.Common.Domain.Models.Planning.EstimationScales;
using Wayd.Common.Domain.Interfaces.ProjectPortfolioManagement;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Models;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.DemandManagement.Application.IntakeDesks.Queries;
using Wayd.DemandManagement.Application.IntakeRequestTags.Queries;
using Wayd.DemandManagement.Application.IntakeRequests;
using Wayd.DemandManagement.Application.IntakeRequests.Dtos;
using Wayd.DemandManagement.Application.IntakeRequests.Queries;
using Wayd.DemandManagement.Application.IntakeRequestTagCategories.Queries;
using Wayd.DemandManagement.Domain.Models;
using Wayd.DemandManagement.Domain.Models.Estimation;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Runs the intake request read handlers against SQL Server: the tier rules translate, a private desk's
/// requests are absent rather than redacted, and a request's history is filtered by tier in the query.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class DemandManagementReadTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 10, 1, 8, 0, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    /// <summary>
    /// Registers the shared application layer's Mapster mappings as its <c>ConfigureServices</c> does at startup,
    /// which the scoring query adapts a scoring model through.
    /// </summary>
    private static readonly Lazy<bool> SharedMappings = new(() =>
    {
        var assembly = typeof(ScoringModelDetailsDto).Assembly;
        TypeAdapterConfig.GlobalSettings.Scan(assembly);
        TypeAdapterConfig.GlobalSettings.ScanInheritedTypes(assembly);
        return true;
    });

    private sealed record Scenario(
        IntakeDesk Open,
        IntakeDesk SummaryOnly,
        IntakeDesk Private,
        Employee Requester,
        Employee Agent,
        Employee Participant,
        IntakeRequest OnOpen,
        IntakeRequest OnSummaryOnly,
        IntakeRequest OnPrivate);

    [Fact]
    public async Task GetIntakeRequests_ForAnOutsider_LeavesThePrivateDesksRequestsOut()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestsQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestsQuery(), ct);

        // Assert
        var ids = result.Select(r => r.Id).ToList();
        ids.Should().Contain([scenario.OnOpen.Id, scenario.OnSummaryOnly.Id]).And.NotContain(scenario.OnPrivate.Id);
    }

    [Fact]
    public async Task GetIntakeRequests_ReadsArrivalAndTimeInStatusFromTheRequestsHistory()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var movedOn = Now.Plus(Duration.FromDays(3));
        await using (var arrange = _fixture.CreateContext())
        {
            var request = await arrange.IntakeRequests.SingleAsync(r => r.Id == scenario.OnOpen.Id, ct);
            var inReview = new StatusRef(request.StatusWorkflowId, Guid.CreateVersion7(), "In Review", StatusCategory.Proposed,
                StatusWorkflow.NoAlias);
            request.ChangeStatus(inReview, null, null, EventActor.System, movedOn).IsSuccess.Should().BeTrue();
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestsQuery(scenario.Open.Id), ct);

        // Assert
        var summary = result.Should().ContainSingle().Subject;
        summary.SubmittedOn.Should().Be(Now);
        summary.StatusChangedOn.Should().Be(movedOn);
    }

    [Fact]
    public async Task GetIntakeRequests_OpenOnly_LeavesOutAClosedRequest()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using (var arrange = _fixture.CreateContext())
        {
            var desk = await arrange.IntakeDesks.SingleAsync(d => d.Id == scenario.Open.Id, ct);
            var channel = await arrange.IntakeChannels.FirstAsync(c => c.IsActive, ct);
            var closed = IntakeRequest.Create(UniqueName("Ask"), "Already decided", null, scenario.Requester.Id,
                scenario.Requester.Id, desk, channel, null, null, IntakeStatuses.Submitted(), EventActor.System, Now).Value;
            var declined = new StatusRef(closed.StatusWorkflowId, Guid.CreateVersion7(), "Declined", StatusCategory.Removed,
                StatusWorkflow.NoAlias);
            closed.ChangeStatus(declined, "Not this year", null, EventActor.System, Now).IsSuccess.Should().BeTrue();
            arrange.IntakeRequests.Add(closed);
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestsQuery(scenario.Open.Id, OpenOnly: true), ct);

        // Assert
        result.Select(r => r.Id).Should().Equal(scenario.OnOpen.Id);
    }

    [Fact]
    public async Task GetIntakeRequests_ForTheRequesterAndThePrivateDesksAgentWithoutAnyClaim_IncludesThePrivateRequest()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var asRequester = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Requester.Id, holdsView: false))
            .Handle(new GetIntakeRequestsQuery(scenario.Private.Id), ct);
        var asAgent = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id, holdsView: false))
            .Handle(new GetIntakeRequestsQuery(scenario.Private.Id), ct);

        // Assert
        asRequester.Select(r => r.Id).Should().Equal(scenario.OnPrivate.Id);
        asAgent.Select(r => r.Id).Should().Equal(scenario.OnPrivate.Id);
    }

    [Fact]
    public async Task GetIntakeRequests_Mine_ReturnsWhatTheCallerRequestedOrSubmittedAndNothingTheyOnlyParticipateIn()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        Guid onBehalf;
        await using (var seeding = _fixture.CreateContext())
        {
            var desk = await seeding.IntakeDesks.SingleAsync(d => d.Id == scenario.SummaryOnly.Id, ct);
            var channel = await seeding.IntakeChannels.SingleAsync(c => c.Id == scenario.OnOpen.ChannelId, ct);
            var request = IntakeRequest.Create(UniqueName("Ask"), "Entered for someone else", null, scenario.Agent.Id,
                scenario.Participant.Id, desk, channel, null, null, IntakeStatuses.Submitted(), EventActor.System, Now).Value;
            seeding.IntakeRequests.Add(request);
            await seeding.SaveChangesAsync(ct);
            onBehalf = request.Id;
        }

        await using var context = _fixture.CreateContext();

        // Act
        var asSubmitter = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Participant.Id))
            .Handle(new GetIntakeRequestsQuery(Mine: true), ct);
        var asRequester = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Requester.Id))
            .Handle(new GetIntakeRequestsQuery(Mine: true), ct);

        // Assert — the participant is on OnOpen but neither requested nor submitted it
        asSubmitter.Select(r => r.Id).Should().Equal(onBehalf);
        asRequester.Select(r => r.Id).Should().BeEquivalentTo(
            [scenario.OnOpen.Id, scenario.OnSummaryOnly.Id, scenario.OnPrivate.Id]);
    }

    [Fact]
    public async Task GetIntakeRequests_AssignedToMeParticipatingAndClosedSince_TranslateAndNarrowTheList()
    {
        // Arrange — the agent is assigned the private request; the participant takes part in the open one; a closed
        // request of the requester's closed before the cut-off
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var closedOn = Now.Plus(Duration.FromDays(2));
        Guid closedId;
        await using (var arrange = _fixture.CreateContext())
        {
            var onPrivate = await arrange.IntakeRequests.SingleAsync(r => r.Id == scenario.OnPrivate.Id, ct);
            onPrivate.ChangeAssignee(scenario.Agent.Id, EventActor.System, Now).IsSuccess.Should().BeTrue();
            var desk = await arrange.IntakeDesks.SingleAsync(d => d.Id == scenario.Open.Id, ct);
            var closed = IntakeRequest.Create(UniqueName("Ask"), "Already decided", null, scenario.Requester.Id,
                scenario.Requester.Id, desk, await arrange.IntakeChannels.FirstAsync(c => c.IsActive, ct), null, null, IntakeStatuses.Submitted(),
                EventActor.System, Now).Value;
            var declined = new StatusRef(closed.StatusWorkflowId, Guid.CreateVersion7(), "Declined", StatusCategory.Removed,
                StatusWorkflow.NoAlias);
            closed.ChangeStatus(declined, "Not this year", null, EventActor.System, closedOn).IsSuccess.Should().BeTrue();
            // A later move between closed statuses, as a desk's workflow change makes, does not reopen the window
            var withdrawn = new StatusRef(closed.StatusWorkflowId, Guid.CreateVersion7(), "Withdrawn", StatusCategory.Removed,
                StatusWorkflow.NoAlias);
            closed.ChangeStatus(withdrawn, "Moved onto the new workflow", null, EventActor.System, closedOn.Plus(Duration.FromDays(5)))
                .IsSuccess.Should().BeTrue();
            arrange.IntakeRequests.Add(closed);
            await arrange.SaveChangesAsync(ct);
            closedId = closed.Id;
        }
        await using var context = _fixture.CreateContext();

        // Act
        var assigned = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id, holdsView: false))
            .Handle(new GetIntakeRequestsQuery(AssignedToMe: true), ct);
        var participating = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Participant.Id, holdsView: false))
            .Handle(new GetIntakeRequestsQuery(Participating: true), ct);
        var closedBefore = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Requester.Id))
            .Handle(new GetIntakeRequestsQuery(Mine: true, ClosedSince: closedOn.Plus(Duration.FromSeconds(1))), ct);
        var closedAfter = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Requester.Id))
            .Handle(new GetIntakeRequestsQuery(Mine: true, ClosedSince: closedOn), ct);

        // Assert
        assigned.Select(r => r.Id).Should().Equal(scenario.OnPrivate.Id);
        participating.Select(r => r.Id).Should().Equal(scenario.OnOpen.Id);
        closedBefore.Select(r => r.Id).Should().BeEquivalentTo([scenario.OnOpen.Id, scenario.OnSummaryOnly.Id, scenario.OnPrivate.Id]);
        closedAfter.Select(r => r.Id).Should().Contain(closedId);
    }

    [Fact]
    public async Task GetIntakeRequestOutcomes_Mine_TranslatesAndReadsEachRequestsOutcomesUnderTheDesksVisibility()
    {
        // Arrange — the same project absorbed the open request and the private one
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var projectId = Guid.CreateVersion7();
        await using (var arrange = _fixture.CreateContext())
        {
            arrange.DemandProjects.Add(new DemandProject(new Source(projectId, new ProjectKey("P" + Guid.NewGuid().ToString("N")[..10]), "Atlas"), Now));
            var requests = await arrange.IntakeRequests.Include(r => r.Outcomes)
                .Where(r => r.Id == scenario.OnOpen.Id || r.Id == scenario.OnPrivate.Id)
                .ToListAsync(ct);
            foreach (var request in requests)
            {
                var accepted = new StatusRef(request.StatusWorkflowId, Guid.CreateVersion7(), "Accepted", StatusCategory.Active,
                    (int)IntakeRequestStatusAlias.Accepted);
                request.ChangeStatus(accepted, null, null, EventActor.System, Now).IsSuccess.Should().BeTrue();
                request.AddOutcome(IntakeRequestOutcomeKind.NewProject, projectId, null, [], scenario.Agent.Id,
                    EventActor.System, Now).IsSuccess.Should().BeTrue();
            }
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var mine = await new GetIntakeRequestOutcomesQueryHandler(context, Principal(scenario.Requester.Id))
            .Handle(new GetIntakeRequestOutcomesQuery(Mine: true, OpenOnly: true), ct);
        var asParticipant = await new GetIntakeRequestOutcomesQueryHandler(context, Principal(scenario.Participant.Id, holdsView: false))
            .Handle(new GetIntakeRequestOutcomesQuery(Participating: true), ct);

        // Assert
        mine.Select(r => r.RequestId).Should().BeEquivalentTo([scenario.OnOpen.Id, scenario.OnPrivate.Id]);
        mine.Should().NotBeEmpty().And.AllSatisfy(r =>
        {
            r.Outcomes.Should().ContainSingle().Which.Project!.Name.Should().Be("Atlas");
            r.DeliverablesMet.Should().BeNull();
        });
        asParticipant.Select(r => r.RequestId).Should().Equal(scenario.OnOpen.Id);
    }

    [Fact]
    public async Task GetIntakeRequest_ProjectsTheSummary()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnOpen.Key)), ct);

        // Assert
        result.Should().NotBeNull();
        var summary = result!.Summary;
        summary.Title.Should().Be(scenario.OnOpen.Title);
        summary.Desk.Id.Should().Be(scenario.Open.Id);
        summary.Requester.Id.Should().Be(scenario.Requester.Id);
        summary.Requester.Name.Should().Be("Intake Probe");
        summary.Channel!.Id.Should().Be(scenario.OnOpen.ChannelId!.Value);
        summary.NeedBy.Should().NotBeNull();
        summary.NeedBy!.Basis.Should().Be(NeedByBasis.Commitment);
        summary.NeedBy.Family.Should().Be(NeedByBasisFamily.ChosenByUs);
        summary.NeedBy.CommittedBy!.Id.Should().Be(scenario.Agent.Id);
        result.CanEdit.Should().BeFalse();
        result.CanRemoveParticipants.Should().BeFalse();
        result.CanDelete.Should().BeFalse();
        result.CanAddParticipants.Should().BeFalse();
    }

    [Fact]
    public async Task GetIntakeRequest_ForAnOutsider_ReturnsSubstanceOnlyOnTheOpenDesk()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();
        var handler = new GetIntakeRequestQueryHandler(context, Principal(Guid.NewGuid()));

        // Act
        var onOpen = await handler.Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnOpen.Id)), ct);
        var onSummaryOnly = await handler.Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnSummaryOnly.Id)), ct);
        var onPrivate = await handler.Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnPrivate.Id)), ct);

        // Assert
        onOpen!.Substance.Should().NotBeNull();
        onOpen.Substance!.Description.Should().Be(scenario.OnOpen.Description);
        onOpen.Substance.SubmittedBy.Id.Should().Be(scenario.Requester.Id);
        onOpen.Substance.Participants.Should().ContainSingle().Which.Employee.Id.Should().Be(scenario.Participant.Id);
        onOpen.Substance.Origin!.SourceSystem.Should().Be("ServicePortal");
        onSummaryOnly!.Substance.Should().BeNull();
        onPrivate.Should().BeNull();
    }

    [Fact]
    public async Task GetIntakeRequest_ForTheRequester_CanEditAndReadsTheSubstance()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestQueryHandler(context, Principal(scenario.Requester.Id))
            .Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnSummaryOnly.Id)), ct);

        // Assert
        result!.Substance.Should().NotBeNull();
        result.CanEdit.Should().BeTrue();
        result.CanAddParticipants.Should().BeTrue();
    }

    [Fact]
    public async Task GetIntakeRequest_ForAViewHolderWhoCannotReadTheDetail_CannotEdit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnSummaryOnly.Id)), ct);

        // Assert — the update carries the description, so the DTO agrees with what the command would refuse
        result!.Substance.Should().BeNull();
        result.CanEdit.Should().BeFalse();
    }

    [Fact]
    public async Task GetIntakeRequestActivities_ForASummaryReader_LeavesSubstanceEventsOutOfThePageAndTheCount()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using (var editing = _fixture.CreateContext())
        {
            var request = await editing.IntakeRequests.SingleAsync(r => r.Id == scenario.OnSummaryOnly.Id, ct);
            request.Retitle("Renamed", IntakeRequestEditor.System, Now.Plus(Duration.FromMinutes(1))).IsSuccess.Should().BeTrue();
            request.UpdateDetails("A new description", null, IntakeRequestEditor.System, Now.Plus(Duration.FromMinutes(2))).IsSuccess.Should().BeTrue();
            await editing.SaveChangesAsync(ct);
        }

        await using var context = _fixture.CreateContext();
        var reader = new ActivityLogReader(context, context);

        // Act
        var asOutsider = await new GetIntakeRequestActivitiesQueryHandler(context, Principal(Guid.NewGuid()), reader)
            .Handle(new GetIntakeRequestActivitiesQuery(new IdOrKey(scenario.OnSummaryOnly.Id), new PageRequest()), ct);
        var asRequester = await new GetIntakeRequestActivitiesQueryHandler(context, Principal(scenario.Requester.Id), reader)
            .Handle(new GetIntakeRequestActivitiesQuery(new IdOrKey(scenario.OnSummaryOnly.Id), new PageRequest()), ct);

        // Assert
        asOutsider!.Items.Select(a => a.EventType).Should().BeEquivalentTo(
            [nameof(IntakeRequestCreatedEventV2), nameof(IntakeRequestRetitledEvent)]);
        asOutsider.TotalCount.Should().Be(2);
        asOutsider.Items.Should().NotBeEmpty().And.OnlyContain(a => a.Employee == null && a.ClientId == null && !a.Payload.Contains("\"actor\""));
        asRequester!.Items.Select(a => a.EventType).Should().Contain(nameof(IntakeRequestDetailsUpdatedEvent));
    }

    [Fact]
    public async Task GetIntakeDesk_ProjectsItsMembersWithTheirRoles()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeDeskQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeDeskQuery(new IdOrKey(scenario.Private.Key)), ct);

        // Assert
        result!.Visibility.Should().Be(IntakeDeskVisibility.Private);
        result.Members.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Employee = new { scenario.Agent.Id, Name = "Intake Probe" },
            Role = IntakeDeskRole.Agent,
        });
    }

    [Fact]
    public async Task GetIntakeDesks_CountWhatIsWaitingOnlyForTheDesksMembers()
    {
        // Arrange — a private desk's numbers never reach anyone outside it
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var asAgent = await new GetIntakeDesksQueryHandler(context, Principal(scenario.Agent.Id, holdsView: false))
            .Handle(new GetIntakeDesksQuery(), ct);
        var asOutsider = await new GetIntakeDesksQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeDesksQuery(), ct);

        // Assert
        var worked = asAgent.Single(d => d.Id == scenario.Private.Id);
        worked.Waiting!.Count.Should().Be(1);
        worked.Waiting.OldestSubmittedOn.Should().NotBeNull();
        worked.CanManage.Should().BeFalse();
        asAgent.Single(d => d.Id == scenario.Open.Id).Waiting.Should().BeNull();
        asOutsider.Single(d => d.Id == scenario.Private.Id).Waiting.Should().BeNull();
    }

    [Fact]
    public async Task GetIntakeDesks_CountWhatAwaitsTriageOnTheDesksTheReaderWorks()
    {
        // Arrange — the private desk scores and estimates; of its two open requests one is assigned, scored and
        // estimated, the other none of these
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await ScorePrivateDesk(scenario, ct);
        await using (var arrange = _fixture.CreateContext())
        {
            var version = new EstimationScaleVersionValues(Guid.NewGuid(), 1, [new("S", true), new("M", true), new("?", false)]);
            var scale = new DemandEstimationScale(new EstimationScaleSnapshot(Guid.NewGuid(), 3, UniqueName("Sizes"), true, [version]), Now);
            arrange.DemandEstimationScales.Add(scale);
            var desk = await arrange.IntakeDesks.SingleAsync(d => d.Id == scenario.Private.Id, ct);
            desk.ChangeEstimationScale(scale, null, [], ScaleChangeEstimateHandling.Keep, EventActor.System, Now).IsSuccess.Should().BeTrue();
            var request = await arrange.IntakeRequests.SingleAsync(r => r.Id == scenario.OnPrivate.Id, ct);
            request.ChangeAssignee(scenario.Agent.Id, EventActor.System, Now).IsSuccess.Should().BeTrue();
            request.ChangeEstimate("S", desk, scale, IntakeRequestEstimateSource.Manual, IntakeRequestEditor.System, Now)
                .IsSuccess.Should().BeTrue();
            arrange.IntakeRequests.Add(IntakeRequest.Create(UniqueName("Ask"), "Not yet triaged", null, scenario.Requester.Id,
                scenario.Requester.Id, desk, await arrange.IntakeChannels.FirstAsync(c => c.IsActive, ct), null, null, IntakeStatuses.Submitted(),
                EventActor.System, Now).Value);
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeDesksQueryHandler(context, Principal(scenario.Agent.Id, holdsView: false))
            .Handle(new GetIntakeDesksQuery(), ct);

        // Assert — ScorePrivateDesk scored two of the three requests
        var waiting = result.Single(d => d.Id == scenario.Private.Id).Waiting!;
        waiting.Count.Should().Be(3);
        waiting.UnassignedCount.Should().Be(2);
        waiting.UnscoredCount.Should().Be(1);
        waiting.UnestimatedCount.Should().Be(2);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task GetIntakeDesk_ForTheDemandManagementAdmin_OffersChangesOnlyWithATokenThatMayWrite(bool isReadOnly, bool expected)
    {
        // Arrange — a read-only token keeps what Administer lets its holder see and loses only the actions
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeDeskQueryHandler(context, Principal(scenario.Agent.Id, holdsAdminister: true, isReadOnly: isReadOnly))
            .Handle(new GetIntakeDeskQuery(new IdOrKey(scenario.Private.Key)), ct);

        // Assert
        result!.Waiting!.Count.Should().Be(1);
        result.CanManage.Should().Be(expected);
        result.CanAdminister.Should().Be(expected);
        result.CanDelete.Should().BeFalse();
    }

    [Fact]
    public async Task GetIntakeRequests_ProjectsTheRequestsTagsInCategoryOrderThenByName()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await using (var arrange = _fixture.CreateContext())
        {
            var first = IntakeRequestTagCategory.Create(UniqueName("Area"), null, allowsMany: true, -2, EventActor.System, Now);
            var second = IntakeRequestTagCategory.Create(UniqueName("Segment"), null, allowsMany: false, -1, EventActor.System, Now);
            var payments = first.AddTag("Payments", null, EventActor.System, Now).Value;
            var billing = first.AddTag("Billing", null, EventActor.System, Now).Value;
            var enterprise = second.AddTag("Enterprise", null, EventActor.System, Now).Value;
            arrange.IntakeRequestTagCategories.AddRange(first, second);
            await arrange.SaveChangesAsync(ct);

            var request = await arrange.IntakeRequests.Include(r => r.Tags).SingleAsync(r => r.Id == scenario.OnOpen.Id, ct);
            var desk = await arrange.IntakeDesks.Include(d => d.TagCategories).SingleAsync(d => d.Id == request.DeskId, ct);
            request.Tag(enterprise, second, desk, EventActor.System, Now).IsSuccess.Should().BeTrue();
            request.Tag(payments, first, desk, EventActor.System, Now).IsSuccess.Should().BeTrue();
            request.Tag(billing, first, desk, EventActor.System, Now).IsSuccess.Should().BeTrue();
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestsQuery(scenario.Open.Id), ct);

        // Assert
        result.Should().ContainSingle().Which.Tags.Select(t => t.Name).Should().Equal("Billing", "Payments", "Enterprise");
    }

    [Fact]
    public async Task GetIntakeRequests_ProjectsAFreeTagAfterTheTagsInCategories_WithNoCategory()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var freeName = UniqueName("follow up");
        await using (var arrange = _fixture.CreateContext())
        {
            var area = IntakeRequestTagCategory.Create(UniqueName("Area"), null, allowsMany: true, -3, EventActor.System, Now);
            var payments = area.AddTag("Payments", null, EventActor.System, Now).Value;
            arrange.IntakeRequestTagCategories.Add(area);
            var free = IntakeRequestTag.CreateFree(freeName, EventActor.System, Now).Value;
            arrange.IntakeRequestTags.Add(free);
            await arrange.SaveChangesAsync(ct);

            var request = await arrange.IntakeRequests.Include(r => r.Tags).SingleAsync(r => r.Id == scenario.OnOpen.Id, ct);
            var desk = await arrange.IntakeDesks.Include(d => d.TagCategories).SingleAsync(d => d.Id == request.DeskId, ct);
            desk.ChangeFreeTags(true, EventActor.System, Now).IsSuccess.Should().BeTrue();
            request.Tag(free, null, desk, EventActor.System, Now).IsSuccess.Should().BeTrue();
            request.Tag(payments, area, desk, EventActor.System, Now).IsSuccess.Should().BeTrue();
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestsQuery(scenario.Open.Id), ct);

        // Assert
        var tags = result.Should().ContainSingle().Which.Tags;
        tags.Select(t => t.Name).Should().Equal("Payments", freeName);
        tags[1].CategoryId.Should().BeNull();
        tags[1].CategoryName.Should().BeNull();
    }

    [Fact]
    public async Task GetIntakeRequestTags_ForAnOutsider_HidesAFreeTagOnlyAPrivateDesksRequestsCarry()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var name = UniqueName("acme reorg");
        await using (var arrange = _fixture.CreateContext())
        {
            var free = IntakeRequestTag.CreateFree(name, EventActor.System, Now).Value;
            arrange.IntakeRequestTags.Add(free);
            await arrange.SaveChangesAsync(ct);

            var request = await arrange.IntakeRequests.Include(r => r.Tags).SingleAsync(r => r.Id == scenario.OnPrivate.Id, ct);
            var desk = await arrange.IntakeDesks.Include(d => d.TagCategories).SingleAsync(d => d.Id == request.DeskId, ct);
            desk.ChangeFreeTags(true, EventActor.System, Now).IsSuccess.Should().BeTrue();
            request.Tag(free, null, desk, EventActor.System, Now).IsSuccess.Should().BeTrue();
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var outsider = await new GetIntakeRequestTagsQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestTagsQuery(Search: name), ct);
        var admin = await new GetIntakeRequestTagsQueryHandler(context, Principal(Guid.NewGuid(), holdsAdminister: true))
            .Handle(new GetIntakeRequestTagsQuery(Search: name), ct);

        // Assert
        outsider.Should().BeEmpty();
        admin.Should().ContainSingle().Which.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task GetIntakeRequestTagCategories_ForAnOutsider_CountsNoRequestOnAPrivateDesk()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var name = UniqueName("Area");
        await using (var arrange = _fixture.CreateContext())
        {
            var area = IntakeRequestTagCategory.Create(name, null, allowsMany: true, 1, EventActor.System, Now);
            var payments = area.AddTag("Payments", null, EventActor.System, Now).Value;
            arrange.IntakeRequestTagCategories.Add(area);
            await arrange.SaveChangesAsync(ct);

            var requests = await arrange.IntakeRequests.Include(r => r.Tags)
                .Where(r => r.Id == scenario.OnOpen.Id || r.Id == scenario.OnPrivate.Id)
                .ToListAsync(ct);
            foreach (var request in requests)
            {
                var desk = await arrange.IntakeDesks.Include(d => d.TagCategories).SingleAsync(d => d.Id == request.DeskId, ct);
                request.Tag(payments, area, desk, EventActor.System, Now).IsSuccess.Should().BeTrue();
            }
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var outsider = await new GetIntakeRequestTagCategoriesQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestTagCategoriesQuery(), ct);
        var admin = await new GetIntakeRequestTagCategoriesQueryHandler(context, Principal(Guid.NewGuid(), holdsAdminister: true))
            .Handle(new GetIntakeRequestTagCategoriesQuery(), ct);

        // Assert
        outsider.Single(c => c.Name == name).Tags.Single().RequestCount.Should().Be(1);
        admin.Single(c => c.Name == name).Tags.Single().RequestCount.Should().Be(2);
    }

    [Fact]
    public async Task GetIntakeRequestScoring_ForTheDesksAgent_TranslatesTheHistoryModelAndRank()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var (modelId, second) = await ScorePrivateDesk(scenario, ct);
        await using var context = _fixture.CreateContext();
        _ = SharedMappings.Value;

        // Act
        var result = await new GetIntakeRequestScoringQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestScoringQuery(scenario.OnPrivate.Id), ct);

        // Assert
        result.Should().NotBeNull();
        result!.ScoringModel!.Id.Should().Be(modelId);
        result.ScoringModel.Version.Should().Be(1);
        result.ScoringModel.Criteria.Should().ContainSingle();
        result.Scores.Should().OnlyContain(s => s.ScoringModel.Id == modelId && s.ScoringModelVersion == 1);
        result.CanScore.Should().BeTrue();
        result.Scores.Select(s => (s.Sequence, s.PrimaryValue)).Should().Equal((2L, 8m), (1L, 1m));
        result.Scores[0].ScoredBy.Id.Should().Be(scenario.Agent.Id);
        result.Scores[0].Ratings.Should().ContainSingle().Which.RatingLevelLabel.Should().Be("High");
        result.Scores[0].Outputs.Should().ContainSingle().Which.IsPrimary.Should().BeTrue();
        result.DeskRank.Should().Be(new IntakeRequestDeskRankDto { Position = 1, Of = 2 });

        var scores = await new GetIntakeRequestScoresQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestScoresQuery(scenario.Private.Id, OpenOnly: true), ct);
        scores.Select(s => (s.RequestId, s.Value, s.IsDeskModel)).Should().Equal((scenario.OnPrivate.Id, 8m, true), (second, 1m, true));
    }

    [Fact]
    public async Task GetIntakeRequestScoring_ForAnOutsider_ReturnsNothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        await ScorePrivateDesk(scenario, ct);
        await using var context = _fixture.CreateContext();

        // Act
        var result = await new GetIntakeRequestScoringQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestScoringQuery(scenario.OnPrivate.Id), ct);
        var scores = await new GetIntakeRequestScoresQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestScoresQuery(scenario.Private.Id), ct);

        // Assert
        result.Should().BeNull();
        scores.Should().BeEmpty();
    }

    [Fact]
    public async Task GetIntakeRequestScores_AfterTheDeskChangesModel_FlagsTheEarlierScoresAndLeavesOutTheUnscored()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var (modelId, second) = await ScorePrivateDesk(scenario, ct);
        await using (var arrange = _fixture.CreateContext())
        {
            var replacement = ScoringModelFamily.Create(UniqueName("Model"), "Replaces the first.", EventActor.System, Now,
                criteria: [("Business Value", "BV", null, null, null)],
                outputs: [("Score", "Score", "BV", true)]);
            replacement.ActivateVersion(replacement.Versions.Single().Id, EventActor.System, Now).IsSuccess.Should().BeTrue();
            arrange.ScoringModelFamilies.Add(replacement);
            var current = await arrange.ScoringModelFamilies.AsNoTracking().SingleAsync(f => f.Id == modelId, ct);
            var desk = await arrange.IntakeDesks.SingleAsync(d => d.Id == scenario.Private.Id, ct);
            desk.ChangeScoringModel(replacement, current, EventActor.System, Now).IsSuccess.Should().BeTrue();
            arrange.IntakeRequests.Add(IntakeRequest.Create(UniqueName("Ask"), "Never scored", null, scenario.Requester.Id,
                scenario.Requester.Id, desk, await arrange.IntakeChannels.FirstAsync(c => c.IsActive, ct), null, null, IntakeStatuses.Submitted(),
                EventActor.System, Now).Value);
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var scores = await new GetIntakeRequestScoresQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestScoresQuery(scenario.Private.Id), ct);
        var mine = await new GetIntakeRequestScoresQueryHandler(context, Principal(scenario.Requester.Id))
            .Handle(new GetIntakeRequestScoresQuery(Mine: true, OpenOnly: true), ct);
        var desks = await new GetIntakeDesksQueryHandler(context, Principal(scenario.Agent.Id, holdsView: false))
            .Handle(new GetIntakeDesksQuery(), ct);

        // Assert
        scores.Should().HaveCount(2).And.OnlyContain(s => !s.IsDeskModel && s.ScoringModel.Id == modelId && s.ScoringModel.Key > 0);
        scores.Select(s => s.RequestId).Should().BeEquivalentTo([scenario.OnPrivate.Id, second]);
        mine.Select(s => s.RequestId).Should().BeEquivalentTo([scenario.OnPrivate.Id, second]);
        // A score from the model the desk left leaves its request unscored, beside the one never scored
        desks.Single(d => d.Id == scenario.Private.Id).Waiting!.UnscoredCount.Should().Be(3);
    }

    /// <summary>
    /// Has the private desk score with a one-criterion model, scores its seeded request Low then High, and a second
    /// request Low; answers the model's family and the second request.
    /// </summary>
    private async Task<(Guid ModelId, Guid SecondRequestId)> ScorePrivateDesk(Scenario scenario, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var family = ScoringModelFamily.Create(UniqueName("Model"), "Scores intake requests.", EventActor.System, Now,
            scales: [("Impact", [("High", 8m), ("Low", 1m)])],
            criteria: [("Business Value", "BV", null, null, "Impact")],
            outputs: [("Score", "Score", "BV", true)]);
        var model = family.Versions.Single();
        model.RequireFamily().ActivateVersion(model.Id, EventActor.System, Now).IsSuccess.Should().BeTrue();
        context.ScoringModelFamilies.Add(family);
        var desk = await context.IntakeDesks.SingleAsync(d => d.Id == scenario.Private.Id, ct);
        desk.ChangeScoringModel(family, null, EventActor.System, Now).IsSuccess.Should().BeTrue();
        var channel = await context.IntakeChannels.FirstAsync(c => c.IsActive, ct);
        var second = IntakeRequest.Create(UniqueName("Ask"), "Another ask", null, scenario.Requester.Id, scenario.Requester.Id,
            desk, channel, null, null, IntakeStatuses.Submitted(), EventActor.System, Now).Value;
        context.IntakeRequests.Add(second);
        var first = await context.IntakeRequests.Include(r => r.Scores).SingleAsync(r => r.Id == scenario.OnPrivate.Id, ct);

        var criterion = model.Criteria.Single();
        var scorer = new IntakeRequestEditor(scenario.Agent.Id, IsDeskAgent: true, EventActor.System);
        void Score(IntakeRequest request, string label)
        {
            var level = model.Scales.Single().Levels.Single(l => l.Label == label);
            request.RecordScore(desk, model, new Dictionary<Guid, decimal> { [criterion.Id] = level.Value },
                new Dictionary<Guid, (Guid, string)> { [criterion.Id] = (level.Id, level.Label) }, scorer, Now)
                .IsSuccess.Should().BeTrue();
        }

        Score(first, "Low");
        Score(first, "High");
        Score(second, "Low");
        await context.SaveChangesAsync(ct);

        return (family.Id, second.Id);
    }

    [Fact]
    public async Task Outcomes_ReadBackOnTheRequestAndFromTheProject_UnderTheDesksVisibility()
    {
        // Arrange — the same project absorbed an open request and a private one; a second outcome on the open
        // request points at a project whose copy has gone
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var projectId = Guid.CreateVersion7();
        var deletedProjectId = Guid.CreateVersion7();
        await using (var arrange = _fixture.CreateContext())
        {
            arrange.DemandProjects.Add(new DemandProject(new Source(projectId, new ProjectKey("P" + Guid.NewGuid().ToString("N")[..10]), "Atlas"), Now));
            var requests = await arrange.IntakeRequests.Include(r => r.Outcomes)
                .Where(r => r.Id == scenario.OnOpen.Id || r.Id == scenario.OnPrivate.Id)
                .ToListAsync(ct);
            foreach (var request in requests)
            {
                var accepted = new StatusRef(request.StatusWorkflowId, Guid.CreateVersion7(), "Accepted", StatusCategory.Active,
                    (int)IntakeRequestStatusAlias.Accepted);
                request.ChangeStatus(accepted, null, null, EventActor.System, Now).IsSuccess.Should().BeTrue();
                request.AddOutcome(IntakeRequestOutcomeKind.ExistingProjectScope, projectId, "Export screen", [], scenario.Agent.Id,
                    EventActor.System, Now).IsSuccess.Should().BeTrue();
            }
            requests.Single(r => r.Id == scenario.OnOpen.Id)
                .AddOutcome(IntakeRequestOutcomeKind.NewProject, deletedProjectId, null, [], scenario.Agent.Id, EventActor.System, Now)
                .IsSuccess.Should().BeTrue();
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var fromProject = await new GetProjectIntakeRequestsQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetProjectIntakeRequestsQuery(projectId), ct);
        var fromProjectAsAgent = await new GetProjectIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetProjectIntakeRequestsQuery(projectId), ct);
        var onRequest = await new GetIntakeRequestQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnOpen.Id)), ct);

        // Assert
        var listed = fromProject.Should().ContainSingle().Subject;
        listed.Request.Id.Should().Be(scenario.OnOpen.Id);
        listed.Kind.Should().Be(IntakeRequestOutcomeKind.ExistingProjectScope);
        listed.Note.Should().Be("Export screen");
        listed.Status.Name.Should().Be("Accepted");
        fromProjectAsAgent.Select(r => r.Request.Id).Should().BeEquivalentTo([scenario.OnOpen.Id, scenario.OnPrivate.Id]);

        onRequest!.Outcomes.Should().HaveCount(2);
        onRequest.Outcomes.Single(o => o.TargetId == projectId).Project!.Name.Should().Be("Atlas");
        onRequest.Outcomes.Single(o => o.TargetId == deletedProjectId).Project.Should().BeNull();
        onRequest.Outcomes.Should().NotBeEmpty().And.AllSatisfy(o => o.AddedBy.Id.Should().Be(scenario.Agent.Id));
    }

    [Fact]
    public async Task WorkItemOutcomes_ReadBackOnTheRequestAndFromTheWorkItem_UnderTheDesksVisibility()
    {
        // Arrange — the same work item delivers an open request and a private one. Demand Management holds no
        // copy of work items, so nothing about the work item is seeded: the outcome stands on its id alone.
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var workItemId = Guid.CreateVersion7();
        await using (var arrange = _fixture.CreateContext())
        {
            var requests = await arrange.IntakeRequests.Include(r => r.Outcomes)
                .Where(r => r.Id == scenario.OnOpen.Id || r.Id == scenario.OnPrivate.Id)
                .ToListAsync(ct);
            foreach (var request in requests)
            {
                var accepted = new StatusRef(request.StatusWorkflowId, Guid.CreateVersion7(), "Accepted", StatusCategory.Active,
                    (int)IntakeRequestStatusAlias.Accepted);
                request.ChangeStatus(accepted, null, null, EventActor.System, Now).IsSuccess.Should().BeTrue();
                request.AddOutcome(IntakeRequestOutcomeKind.WorkItem, workItemId, "The export screen", [], scenario.Agent.Id,
                    EventActor.System, Now).IsSuccess.Should().BeTrue();
            }
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var fromWorkItem = await new GetWorkItemIntakeRequestsQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetWorkItemIntakeRequestsQuery(workItemId), ct);
        var fromWorkItemAsAgent = await new GetWorkItemIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetWorkItemIntakeRequestsQuery(workItemId), ct);
        var onRequest = await new GetIntakeRequestQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnOpen.Id)), ct);

        // Assert
        var listed = fromWorkItem.Should().ContainSingle().Subject;
        listed.Request.Id.Should().Be(scenario.OnOpen.Id);
        listed.Note.Should().Be("The export screen");
        listed.Status.Name.Should().Be("Accepted");
        fromWorkItemAsAgent.Select(r => r.Request.Id).Should().BeEquivalentTo([scenario.OnOpen.Id, scenario.OnPrivate.Id]);

        var outcome = onRequest!.Outcomes.Should().ContainSingle().Subject;
        outcome.Kind.Should().Be(IntakeRequestOutcomeKind.WorkItem);
        outcome.TargetId.Should().Be(workItemId);
        outcome.Project.Should().BeNull();
        outcome.AddedBy.Id.Should().Be(scenario.Agent.Id);
    }

    [Fact]
    public async Task MappedOutcomes_ReadBackWithTheirDeliverablesCopies_AndTheProjectsChoices()
    {
        // Arrange — an outcome mapped to an accepted deliverable and to one since deleted from the project; a
        // third deliverable of the project is unmapped
        var ct = TestContext.Current.CancellationToken;
        var scenario = await Seed(ct);
        var projectId = Guid.CreateVersion7();
        var accepted = new DeliverableSource(Guid.CreateVersion7(), projectId, "Reports", StatusCategory.Done, ProjectDeliverableStatusAlias.Accepted);
        var unmapped = new DeliverableSource(Guid.CreateVersion7(), projectId, "Archive", StatusCategory.Proposed, ProjectDeliverableStatusAlias.NotStarted);
        var deletedId = Guid.CreateVersion7();
        await using (var arrange = _fixture.CreateContext())
        {
            arrange.DemandProjects.Add(new DemandProject(new Source(projectId, new ProjectKey("P" + Guid.NewGuid().ToString("N")[..10]), "Atlas"), Now));
            arrange.DemandProjectDeliverables.AddRange(new DemandProjectDeliverable(accepted, Now), new DemandProjectDeliverable(unmapped, Now));
            var request = await arrange.IntakeRequests.Include(r => r.Outcomes).SingleAsync(r => r.Id == scenario.OnPrivate.Id, ct);
            var acceptedStatus = new StatusRef(request.StatusWorkflowId, Guid.CreateVersion7(), "Accepted", StatusCategory.Active,
                (int)IntakeRequestStatusAlias.Accepted);
            request.ChangeStatus(acceptedStatus, null, null, EventActor.System, Now).IsSuccess.Should().BeTrue();
            request.AddOutcome(IntakeRequestOutcomeKind.ExistingProjectScope, projectId, "Export screen", [accepted.Id, deletedId],
                scenario.Agent.Id, EventActor.System, Now).IsSuccess.Should().BeTrue();
            await arrange.SaveChangesAsync(ct);
        }
        await using var context = _fixture.CreateContext();

        // Act
        var onRequest = await new GetIntakeRequestQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestQuery(new IdOrKey(scenario.OnPrivate.Id)), ct);
        var fromProject = await new GetProjectIntakeRequestsQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetProjectIntakeRequestsQuery(projectId), ct);
        var choices = await new GetIntakeRequestProjectDeliverablesQueryHandler(context, Principal(scenario.Agent.Id))
            .Handle(new GetIntakeRequestProjectDeliverablesQuery(scenario.OnPrivate.Id, projectId), ct);
        var choicesForSomeoneElse = await new GetIntakeRequestProjectDeliverablesQueryHandler(context, Principal(Guid.NewGuid()))
            .Handle(new GetIntakeRequestProjectDeliverablesQuery(scenario.OnPrivate.Id, projectId), ct);

        // Assert
        var outcome = onRequest!.Outcomes.Should().ContainSingle().Subject;
        outcome.Deliverables.Select(d => (d.Id, d.Name, d.StatusAlias, d.IsOnProject)).Should().Equal(
            (accepted.Id, "Reports", ProjectDeliverableStatusAlias.Accepted, true),
            (deletedId, null, null, false));
        outcome.IsMet.Should().BeTrue();
        onRequest.DeliverablesMet.Should().BeTrue();

        fromProject.Should().ContainSingle().Which.DeliverableIds.Should().BeEquivalentTo([accepted.Id, deletedId]);

        choices!.Select(d => (d.Id, d.Name, d.StatusAlias)).Should().Equal(
            (unmapped.Id, "Archive", ProjectDeliverableStatusAlias.NotStarted),
            (accepted.Id, "Reports", ProjectDeliverableStatusAlias.Accepted));
        choicesForSomeoneElse.Should().BeNull("only an agent on the request's desk is offered the choice");
    }

    private sealed record Source(Guid Id, ProjectKey Key, string Name, string Description = "desc",
        LifecycleCategory LifecycleCategory = LifecycleCategory.NotStarted) : ISimpleProjectWithLifecycle;

    private sealed record DeliverableSource(Guid Id, Guid ProjectId, string Name, StatusCategory StatusCategory,
        ProjectDeliverableStatusAlias StatusAlias) : ISimpleProjectDeliverable;

    private static ICurrentPrincipal Principal(Guid employeeId, bool holdsView = true, bool holdsAdminister = false,
        bool isReadOnly = false)
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.Setup(p => p.IsReadOnly).Returns(isReadOnly);
        principal.Setup(p => p.HoldsPermission(IntakeRequestAuthorization.AdministerPermission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(holdsAdminister);
        principal.Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>())).ReturnsAsync(employeeId);
        principal.Setup(p => p.HasPermission(IntakeRequestAuthorization.ViewPermission, It.IsAny<CancellationToken>())).ReturnsAsync(holdsView);
        principal.Setup(p => p.HoldsPermission(IntakeRequestAuthorization.ViewPermission, It.IsAny<CancellationToken>())).ReturnsAsync(holdsView);
        return principal.Object;
    }

    private async Task<Scenario> Seed(CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();

        var requester = SeedEmployee(context);
        var agent = SeedEmployee(context);
        var participant = SeedEmployee(context);
        await context.SaveChangesAsync(ct);

        IntakeDesk Desk(IntakeDeskVisibility visibility, params Guid[] agents) =>
            IntakeDesk.Create(UniqueName("Desk"), "Anything", visibility, true, true, true,
                [.. agents.Select(id => new IntakeDeskMemberDetails(id, IntakeDeskRole.Agent))], EventActor.System, Now);

        var open = Desk(IntakeDeskVisibility.Open);
        var summaryOnly = Desk(IntakeDeskVisibility.SummaryOnly);
        var @private = Desk(IntakeDeskVisibility.Private, agent.Id);
        var channel = IntakeChannel.Create(UniqueName("Channel"), null, 1, EventActor.System, Now);
        context.IntakeDesks.AddRange(open, summaryOnly, @private);
        context.IntakeChannels.Add(channel);
        await context.SaveChangesAsync(ct);

        var needBy = IntakeRequestNeedBy.Create(new LocalDate(2026, 12, 31), NeedByBasis.Commitment, "Steering committee",
            agent.Id, new LocalDate(2026, 9, 3)).Value;
        var origin = IntakeRequestOrigin.Create("ServicePortal", UniqueName("REQ"), null).Value;

        IntakeRequest Request(IntakeDesk desk, IntakeRequestNeedBy? withNeedBy = null, IntakeRequestOrigin? withOrigin = null) =>
            IntakeRequest.Create(UniqueName("Ask"), "What is being asked for", null, requester.Id, requester.Id, desk, channel,
                withNeedBy, withOrigin, IntakeStatuses.Submitted(), EventActor.System, Now).Value;

        var onOpen = Request(open, needBy, origin);
        onOpen.AddParticipant(participant.Id, requester.Id, EventActor.System, Now).IsSuccess.Should().BeTrue();
        var onSummaryOnly = Request(summaryOnly);
        var onPrivate = Request(@private);
        context.IntakeRequests.AddRange(onOpen, onSummaryOnly, onPrivate);
        await context.SaveChangesAsync(ct);

        return new Scenario(open, summaryOnly, @private, requester, agent, participant, onOpen, onSummaryOnly, onPrivate);
    }

    private static string UniqueName(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..30];

    private static Employee SeedEmployee(WaydDbContext context)
    {
        var employee = Employee.Create(
            new PersonName("Intake", null, "Probe"),
            $"{Guid.NewGuid():N}"[..12],
            Now,
            new EmailAddress($"{Guid.NewGuid():N}"[..12] + "@acme.example"),
            jobTitle: null,
            department: null,
            officeLocation: null,
            managerId: null,
            isActive: true,
            employeeType: null,
            EventActor.System,
            Now);

        context.Employees.Add(employee);
        return employee;
    }
}
