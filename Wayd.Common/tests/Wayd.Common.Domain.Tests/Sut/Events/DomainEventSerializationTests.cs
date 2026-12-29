using System.Text.Json;
using System.Text.Json.Nodes;
using NodaTime.Serialization.SystemTextJson;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Enums.DemandManagement;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.Enums.StrategicManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.AppIntegration;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Domain.Events.DemandManagement;
using Wayd.Common.Domain.Events.Identity;
using Wayd.Common.Domain.Events.Kpis;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Domain.Events.Planning.EstimationScales;
using Wayd.Common.Domain.Events.Planning.Iterations;
using Wayd.Common.Domain.Events.Planning.PlanningIntervalObjectives;
using Wayd.Common.Domain.Events.Planning.PlanningIntervals;
using Wayd.Common.Domain.Events.Planning.Risks;
using Wayd.Common.Domain.Events.Planning.Roadmaps;
using Wayd.Common.Domain.Events.ProductManagement;
using Wayd.Common.Domain.Events.ProductManagement.Incidents;
using Wayd.Common.Domain.Events.ProjectPortfolioManagement;
using Wayd.Common.Domain.Events.Scoring;
using Wayd.Common.Domain.Events.Settings;
using Wayd.Common.Domain.Events.StatusWorkflows;
using Wayd.Common.Domain.Events.StrategicManagement;
using Wayd.Common.Domain.Events.WorkManagement.WorkIterations;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Domain.Interfaces.Planning.Iterations;
using Wayd.Common.Domain.Interfaces.ProjectPortfolioManagement;
using Wayd.Common.Domain.Interfaces.StrategicManagement;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Models.Planning.Iterations;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Domain.Settings;
using Wayd.Common.Models;

namespace Wayd.Common.Domain.Tests.Sut.Events;

/// <summary>
/// Domain events must survive a System.Text.Json round-trip for Wolverine's durable outbox: an event only
/// becomes durable once it can be written to and read back from the envelope store. These tests guard the
/// concrete events whose members are the ones most likely to break serialization — NodaTime types
/// (<see cref="Instant"/>, <see cref="LocalDate"/>), value objects with parameterized constructors
/// (<see cref="TeamCode"/>, <see cref="LocalDateRange"/>), a value type with a private constructor and
/// init-only properties (<see cref="IntegrationState{TId}"/>), and collection members.
///
/// The serializer configuration here mirrors what the Wolverine host registers
/// (<c>UseSystemTextJsonForSerialization(json =&gt; json.ConfigureForNodaTime(...))</c>) so a member that
/// would silently fail to round-trip through the outbox fails here first, in a fast unit test, rather than
/// only when an event is routed durably.
/// </summary>
public sealed class DomainEventSerializationTests
{
    // Same configuration the Wolverine durable outbox uses (WolverineConfiguration.ConfigureWayd).
    private static readonly JsonSerializerOptions Options =
        new JsonSerializerOptions().ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);

    [Fact]
    public void TeamCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — a value object (TeamCode), an enum, NodaTime LocalDate/Instant, and primitives.
        var original = new TeamCreatedEvent(
            id: Guid.NewGuid(),
            key: 42,
            code: new TeamCode("ABC123"),
            name: "Replication Test Team",
            description: "A team used to exercise durable serialization.",
            type: TeamType.Team,
            activeDate: new LocalDate(2026, 1, 15),
            inactiveDate: new LocalDate(2026, 12, 31),
            isActive: true,
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var json = JsonSerializer.Serialize(original, Options);
        var roundTripped = RoundTrip(original);

        // Assert
        json.Should().Contain("\"Code\":\"ABC123\"");
        json.Should().NotContain("\"Code\":{\"Value\"");
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Should().Be(original.Key);
        roundTripped.Code.Value.Should().Be(original.Code.Value);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Description.Should().Be(original.Description);
        roundTripped.Type.Should().Be(original.Type);
        roundTripped.ActiveDate.Should().Be(original.ActiveDate);
        roundTripped.InactiveDate.Should().Be(original.InactiveDate);
        roundTripped.IsActive.Should().Be(original.IsActive);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void ApplicationUserLockedOutEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — an Instant in the payload, beside the one every event carries.
        var original = new ApplicationUserLockedOutEvent(
            Guid.NewGuid().ToString(),
            Instant.FromUtc(2026, 1, 15, 9, 45, 0),
            EventActor.System,
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.UserId.Should().Be(original.UserId);
        roundTripped.LockedUntil.Should().Be(original.LockedUntil);
    }

    [Fact]
    public void ApplicationUserConnectedApplicationApprovedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — an enum bound through the constructor.
        var original = new ApplicationUserConnectedApplicationApprovedEvent(
            Guid.NewGuid().ToString(),
            "https://agent.acme.example/client.json",
            TokenScope.Read,
            EventActor.User("user-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.UserId.Should().Be(original.UserId);
        roundTripped.ClientId.Should().Be(original.ClientId);
        roundTripped.Scope.Should().Be(original.Scope);
    }

    [Fact]
    public void ApplicationUserElevationEvents_RoundTripThroughDurableSerializer()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var now = Instant.FromUtc(2026, 1, 15, 9, 30, 0);
        var started = new ApplicationUserElevationStartedEvent(userId, [ElevationArea.Roadmaps], "Clean up after a leaver", now + Duration.FromHours(4), EventActor.User(userId), now);
        var added = new ApplicationUserElevationAreasAddedEvent(userId, [ElevationArea.TimeAway], [ElevationArea.Roadmaps, ElevationArea.TimeAway], EventActor.User(userId), now);
        var ended = new ApplicationUserElevationEndedEvent(userId, [ElevationArea.Roadmaps, ElevationArea.TimeAway], EventActor.User(userId), now);

        // Act
        var startedAgain = RoundTrip(started);
        var addedAgain = RoundTrip(added);
        var endedAgain = RoundTrip(ended);

        // Assert
        startedAgain.UserId.Should().Be(userId);
        startedAgain.Areas.Should().Equal(started.Areas);
        startedAgain.Reason.Should().Be(started.Reason);
        startedAgain.EndsAt.Should().Be(started.EndsAt);
        addedAgain.Added.Should().Equal(added.Added);
        addedAgain.Areas.Should().Equal(added.Areas);
        endedAgain.Areas.Should().Equal(ended.Areas);
    }

    [Fact]
    public void ApplicationUserRolesChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — string arrays bound through the constructor, one of them empty.
        var original = new ApplicationUserRolesChangedEvent(
            Guid.NewGuid().ToString(),
            ["role-c"],
            [],
            ["role-a", "role-c"],
            EventActor.User("admin-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Added.Should().Equal(original.Added);
        roundTripped.Removed.Should().BeEmpty();
        roundTripped.Roles.Should().Equal(original.Roles);
    }

    [Fact]
    public void ApplicationRoleDetailsUpdatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — a nested record whose own members can be null.
        var original = new ApplicationRoleDetailsUpdatedEvent(
            Guid.NewGuid().ToString(),
            "Lead Planner",
            null,
            new ApplicationRoleDetails("Planner", "Plans things"),
            EventActor.User("admin-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Description.Should().BeNull();
        roundTripped.Previous.Should().Be(original.Previous);
    }

    [Fact]
    public void SystemSettingsSectionValuesChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — JsonElement members, which must come back as the objects they were, not as strings.
        var original = new SystemSettingsSectionValuesChangedEvent(
            Guid.NewGuid(),
            "scheduling",
            SettingsScope.System,
            1,
            JsonSerializer.SerializeToElement(new { defaultTimeZone = "UTC", defaultCommitmentGraceDays = 1 }),
            JsonSerializer.SerializeToElement(new { defaultTimeZone = "Europe/London", defaultCommitmentGraceDays = 2 }),
            EventActor.User("admin-1"),
            Instant.FromUtc(2026, 9, 26, 12, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Key.Should().Be("scheduling");
        roundTripped.Scope.Should().Be(SettingsScope.System);
        roundTripped.SchemaVersion.Should().Be(1);
        roundTripped.Previous.GetProperty("defaultTimeZone").GetString().Should().Be("UTC");
        roundTripped.Current.GetProperty("defaultTimeZone").GetString().Should().Be("Europe/London");
        roundTripped.Current.GetProperty("defaultCommitmentGraceDays").GetInt32().Should().Be(2);
    }

    [Fact]
    public void ProjectCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — ProjectKey value object, LocalDateRange value object, and the Dictionary<int, Guid[]>
        // roles collection, alongside NodaTime members.
        var roles = new Dictionary<int, Guid[]>
        {
            [1] = [Guid.NewGuid(), Guid.NewGuid()],
            [2] = [Guid.NewGuid()],
        };
        var strategicThemes = new[] { Guid.NewGuid(), Guid.NewGuid() };

        var original = new ProjectCreatedEvent(
            project: new SimpleProjectStub(Guid.NewGuid(), new ProjectKey("PROJ01"), "Delivery Project", "desc"),
            expenditureCategoryId: 7,
            statusId: 3,
            dateRange: new LocalDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 6, 30)),
            portfolioId: Guid.NewGuid(),
            programId: Guid.NewGuid(),
            businessCase: "Replaces the manual reconciliation run each month.",
            expectedBenefits: "Two days of analyst time returned per month.",
            roles: roles,
            strategicThemes: strategicThemes,
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var json = JsonSerializer.Serialize(original, Options);
        var roundTripped = RoundTrip(original);

        // Assert
        json.Should().Contain("\"Key\":\"PROJ01\"");
        json.Should().NotContain("\"Key\":{\"Value\"");
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Value.Should().Be(original.Key.Value);
        roundTripped.ExpenditureCategoryId.Should().Be(original.ExpenditureCategoryId);
        roundTripped.StatusId.Should().Be(original.StatusId);
        roundTripped.DateRange!.Start.Should().Be(original.DateRange!.Start);
        roundTripped.DateRange!.End.Should().Be(original.DateRange!.End);
        roundTripped.PortfolioId.Should().Be(original.PortfolioId);
        roundTripped.ProgramId.Should().Be(original.ProgramId);
        roundTripped.Roles.Should().BeEquivalentTo(original.Roles);
        roundTripped.StrategicThemes.Should().BeEquivalentTo(original.StrategicThemes);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void ProgramCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — same aggregate-constructor shape as ProjectCreatedEvent (an ISimpleProgram param that
        // STJ cannot bind), fixed with a [JsonConstructor]; int Key rather than a value object.
        var roles = new Dictionary<int, Guid[]> { [1] = [Guid.NewGuid()] };

        var original = new ProgramCreatedEvent(
            project: new SimpleProgramStub(Guid.NewGuid(), 88, "Delivery Program", "desc"),
            statusId: 2,
            dateRange: new LocalDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 6, 30)),
            portfolioId: Guid.NewGuid(),
            roles: roles,
            strategicThemes: [Guid.NewGuid()],
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Should().Be(original.Key);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.StatusId.Should().Be(original.StatusId);
        roundTripped.DateRange!.Start.Should().Be(original.DateRange!.Start);
        roundTripped.PortfolioId.Should().Be(original.PortfolioId);
        roundTripped.Roles.Should().BeEquivalentTo(original.Roles);
        roundTripped.StrategicThemes.Should().BeEquivalentTo(original.StrategicThemes);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void IterationCreatedEventV3_RoundTripsThroughDurableSerializer()
    {
        // Arrange — an ISimpleIteration aggregate-constructor event (fixed with a [JsonConstructor]) whose
        // IterationDateRange value object carries nullable NodaTime LocalDates.
        var original = new IterationCreatedEventV3(
            iteration: new SimpleIterationStub(
                Guid.NewGuid(),
                7,
                "Sprint 7",
                IterationType.Iteration,
                new IterationDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 1, 14)),
                Guid.NewGuid()),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Should().Be(original.Key);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Type.Should().Be(original.Type);
        roundTripped.DateRange.Start.Should().Be(original.DateRange.Start);
        roundTripped.DateRange.End.Should().Be(original.DateRange.End);
        roundTripped.TeamId.Should().Be(original.TeamId);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
        roundTripped.EventVersion.Should().Be("3.0");
    }

    [Fact]
    public void IterationCreatedEventV2_RoundTripsThroughDurableSerializer()
    {
        // Arrange
#pragma warning disable CS0618 // retired, but payloads written as it must still round-trip
        var original = new IterationCreatedEventV2(
            Guid.NewGuid(),
            7,
            "Sprint 7",
            IterationType.Iteration,
            IterationState.Active,
            new IterationDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 1, 14)),
            Guid.NewGuid(),
            EventActor.System,
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));
#pragma warning restore CS0618

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.State.Should().Be(original.State);
        roundTripped.DateRange.Should().Be(original.DateRange);
        roundTripped.TeamId.Should().Be(original.TeamId);
    }

    [Fact]
    public void IntegrationStateChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — the closed-generic event whose IntegrationState<TId> has a private constructor and
        // init-only properties; this is the shape most at risk of failing to deserialize.
        var state = IntegrationState<Guid>.Create(Guid.NewGuid(), isActive: true);
        var original = new IntegrationStateChangedEvent<Guid>(
            SystemContext.WorkWorkProcess,
            state,
            EventActor.System,
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.SystemContext.Should().Be(original.SystemContext);
        roundTripped.IntegrationState.InternalId.Should().Be(original.IntegrationState.InternalId);
        roundTripped.IntegrationState.IsActive.Should().Be(original.IntegrationState.IsActive);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

#pragma warning disable CS0618 // retired, but payloads written as it must still round-trip
    [Fact]
    public void IntakeRequestCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — the nested need-by record with LocalDates, an enum and nullable ids
        var needBy = new IntakeRequestNeedByDetails(new LocalDate(2026, 12, 31), NeedByBasis.Commitment, "Steering committee",
            Guid.NewGuid(), new LocalDate(2026, 9, 3));
        var original = new IntakeRequestCreatedEvent(Guid.NewGuid(), 42, "Export invoices", Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), needBy, Guid.NewGuid(), StatusCategory.Proposed, IntakeRequestStatusAlias.Submitted,
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
        roundTripped.NeedBy.Should().Be(needBy);
    }
#pragma warning restore CS0618

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IntakeRequestCreatedEventV2_RoundTripsThroughDurableSerializer(bool withChannel)
    {
        // Arrange — a request submitted to a desk that offers no channel carries none
        var needBy = new IntakeRequestNeedByDetails(new LocalDate(2026, 12, 31), NeedByBasis.Commitment, "Steering committee",
            Guid.NewGuid(), new LocalDate(2026, 9, 3));
        var original = new IntakeRequestCreatedEventV2(Guid.NewGuid(), 42, "Export invoices", Guid.NewGuid(),
            withChannel ? Guid.NewGuid() : null, Guid.NewGuid(), needBy, Guid.NewGuid(), StatusCategory.Proposed,
            IntakeRequestStatusAlias.Submitted, EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void IntakeRequestChannelChangedEventV2_RoundTripsThroughDurableSerializer(bool hadChannel, bool hasChannel)
    {
        // Arrange — a channel set, changed or cleared
        var original = new IntakeRequestChannelChangedEventV2(Guid.NewGuid(), 42, hadChannel ? Guid.NewGuid() : null,
            hasChannel ? Guid.NewGuid() : null, EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

#pragma warning disable CS0618 // the retired type is exactly what is under test
    [Fact]
    public void IntakeRequestChannelChangedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange — the frozen 1.0 contract, from when every request had a channel. Nothing raises it any more,
        // so only a stored payload can prove the retired type still reads what it once wrote.
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000011",
              "Key": 42,
              "FromChannelId": "019f2a10-0000-7000-8000-000000000012",
              "ToChannelId": "019f2a10-0000-7000-8000-000000000013",
              "Timestamp": "2026-10-01T08:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000014",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var read = JsonSerializer.Deserialize<IntakeRequestChannelChangedEvent>(payload, Options)!;

        // Assert
        read.FromChannelId.Should().Be(Guid.Parse("019f2a10-0000-7000-8000-000000000012"));
        read.ToChannelId.Should().Be(Guid.Parse("019f2a10-0000-7000-8000-000000000013"));
        read.EventVersion.Should().Be("1.0");
    }
#pragma warning restore CS0618

    [Fact]
    public void IntakeRequestStatusChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — both ends of the status and of the surviving request, one end of each cleared
        var original = new IntakeRequestStatusChangedEvent(Guid.NewGuid(), 42,
            Guid.NewGuid(), StatusCategory.Removed, IntakeRequestStatusAlias.Duplicate,
            Guid.NewGuid(), StatusCategory.Proposed, IntakeRequestStatusAlias.None,
            Guid.NewGuid(), null, EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void IntakeRequestAssigneeChangedEvent_RoundTripsThroughDurableSerializer(bool hadAssignee, bool hasAssignee)
    {
        // Arrange
        var original = new IntakeRequestAssigneeChangedEvent(Guid.NewGuid(), 42, hadAssignee ? Guid.NewGuid() : null,
            hasAssignee ? Guid.NewGuid() : null, EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeRequestDetailsUpdatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — expected benefits set at one end and cleared at the other
        var original = new IntakeRequestDetailsUpdatedEvent(Guid.NewGuid(), 42, "Export invoices nightly", null,
            "Export invoices", "Saves a day a month", EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeRequestRetitledEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new IntakeRequestRetitledEvent(Guid.NewGuid(), 42, "Export invoices", "Export invoices nightly",
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void WorkflowAssignmentRemovedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — the scope gone, so it follows no workflow
        var original = new WorkflowAssignmentRemovedEvent("demand.intake-request", Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(), null,
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeRequestWithdrawnEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new IntakeRequestWithdrawnEvent(Guid.NewGuid(), 42,
            Guid.NewGuid(), StatusCategory.Active, IntakeRequestStatusAlias.Accepted,
            Guid.NewGuid(), StatusCategory.Removed, EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

#pragma warning disable CS0618 // retired, but payloads written as it must still be read
    [Fact]
    public void IntakeRequestCreatedEvent_WrittenBeforeStatuses_ReadsAsProposedWithNoStatus()
    {
        // Arrange — a 1.0 payload, from before requests had a status
        var original = new IntakeRequestCreatedEvent(Guid.NewGuid(), 42, "Export invoices", Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), null, Guid.NewGuid(), StatusCategory.Proposed, IntakeRequestStatusAlias.Submitted,
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));
        var payload = JsonNode.Parse(JsonSerializer.Serialize(original, Options))!.AsObject();
        payload.Remove(nameof(IntakeRequestCreatedEvent.StatusId)).Should().BeTrue();
        payload.Remove(nameof(IntakeRequestCreatedEvent.StatusCategory)).Should().BeTrue();
        payload.Remove(nameof(IntakeRequestCreatedEvent.StatusAlias)).Should().BeTrue();

        // Act
        var read = JsonSerializer.Deserialize<IntakeRequestCreatedEvent>(payload.ToJsonString(), Options)!;

        // Assert
        read.StatusId.Should().Be(Guid.Empty);
        read.StatusCategory.Should().Be(StatusCategory.Proposed);
        read.StatusAlias.Should().Be(IntakeRequestStatusAlias.None);
    }
#pragma warning restore CS0618

    [Fact]
    public void IntakeRequestOutcomeAddedEvent_WrittenBeforeDeliverables_ReadsAsMappingNone()
    {
        // Arrange — a 1.1 payload, from before outcomes could be mapped to deliverables
        var original = new IntakeRequestOutcomeAddedEvent(Guid.NewGuid(), 42, IntakeRequestOutcomeKind.ExistingProjectScope,
            Guid.NewGuid(), "Export screen", [Guid.NewGuid()], [Guid.NewGuid()], EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));
        var payload = JsonNode.Parse(JsonSerializer.Serialize(original, Options))!.AsObject();
        payload.Remove(nameof(IntakeRequestOutcomeAddedEvent.DeliverableIds)).Should().BeTrue();

        // Act
        var read = JsonSerializer.Deserialize<IntakeRequestOutcomeAddedEvent>(payload.ToJsonString(), Options)!;

        // Assert
        read.DeliverableIds.Should().BeEmpty();
        read.TargetIds.Should().Equal(original.TargetIds);
    }

    [Fact]
    public void IntakeRequestOutcomeRemovedEvent_WrittenBeforeDeliverables_ReadsAsMappingNone()
    {
        // Arrange — a 1.1 payload, from before outcomes could be mapped to deliverables
        var original = new IntakeRequestOutcomeRemovedEvent(Guid.NewGuid(), 42, IntakeRequestOutcomeKind.NewProject,
            Guid.NewGuid(), null, [], [Guid.NewGuid()], EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));
        var payload = JsonNode.Parse(JsonSerializer.Serialize(original, Options))!.AsObject();
        payload.Remove(nameof(IntakeRequestOutcomeRemovedEvent.DeliverableIds)).Should().BeTrue();

        // Act
        var read = JsonSerializer.Deserialize<IntakeRequestOutcomeRemovedEvent>(payload.ToJsonString(), Options)!;

        // Assert
        read.DeliverableIds.Should().BeEmpty();
    }

    [Fact]
    public void IntakeRequestOutcomeDeliverablesChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new IntakeRequestOutcomeDeliverablesChangedEvent(Guid.NewGuid(), 42, Guid.NewGuid(),
            [Guid.NewGuid()], [Guid.NewGuid()], [Guid.NewGuid(), Guid.NewGuid()], EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeRequestNeedByChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — both ends, the second one cleared
        var from = new IntakeRequestNeedByDetails(new LocalDate(2026, 12, 31), NeedByBasis.Regulatory, "PCI DSS 4.0", null, null);
        var original = new IntakeRequestNeedByChangedEvent(Guid.NewGuid(), 42, from, null, EventActor.System,
            Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.From.Should().Be(from);
        roundTripped.To.Should().BeNull();
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void IntakeDeskCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — an enum, and a list of members each carrying an enum of its own
        var original = new IntakeDeskCreatedEvent(Guid.NewGuid(), 3, "IT", "Internal tools", IntakeDeskVisibility.Private,
            true, true, false,
            [new IntakeDeskMemberDetails(Guid.NewGuid(), IntakeDeskRole.Admin), new IntakeDeskMemberDetails(Guid.NewGuid(), IntakeDeskRole.Agent)],
            [Guid.NewGuid()],
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeDeskCreatedEvent_WrittenBeforeTriagers_ReadsAsNoTriagers()
    {
        // Arrange — a 1.0 payload, from before desks had triagers
        var original = new IntakeDeskCreatedEvent(Guid.NewGuid(), 3, "IT", "Internal tools", IntakeDeskVisibility.Open,
            true, true, true, [new IntakeDeskMemberDetails(Guid.NewGuid(), IntakeDeskRole.Agent)], [Guid.NewGuid()],
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));
        var payload = JsonNode.Parse(JsonSerializer.Serialize(original, Options))!.AsObject();
        payload.Remove(nameof(IntakeDeskCreatedEvent.Triagers)).Should().BeTrue();

        // Act
        var read = JsonSerializer.Deserialize<IntakeDeskCreatedEvent>(payload.ToJsonString(), Options)!;

        // Assert
        read.Triagers.Should().BeEmpty();
        read.Members.Should().BeEquivalentTo(original.Members);
    }

    [Fact]
    public void IntakeDeskTriagersChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var staying = Guid.NewGuid();
        var added = Guid.NewGuid();
        var original = new IntakeDeskTriagersChangedEvent(Guid.NewGuid(), 3, [added], [Guid.NewGuid()], [staying, added],
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeDeskMembersChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — lists of records, each carrying enums
        var promoted = Guid.NewGuid();
        var original = new IntakeDeskMembersChangedEvent(Guid.NewGuid(), 3,
            [new IntakeDeskMemberDetails(Guid.NewGuid(), IntakeDeskRole.Agent)],
            [new IntakeDeskMemberDetails(Guid.NewGuid(), IntakeDeskRole.Admin)],
            [new IntakeDeskRoleChange(promoted, IntakeDeskRole.Agent, IntakeDeskRole.Admin)],
            [new IntakeDeskMemberDetails(promoted, IntakeDeskRole.Admin)],
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeRequestReroutedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — both desks and both visibilities
        var original = new IntakeRequestReroutedEvent(Guid.NewGuid(), 42, Guid.NewGuid(), Guid.NewGuid(),
            IntakeDeskVisibility.Private, IntakeDeskVisibility.Open, EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeRequestParticipantAddedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — the resulting participant set
        var original = new IntakeRequestParticipantAddedEvent(Guid.NewGuid(), 42, Guid.NewGuid(), [Guid.NewGuid(), Guid.NewGuid()],
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void IntakeRequestParticipantRemovedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — the resulting participant set, here empty
        var original = new IntakeRequestParticipantRemovedEvent(Guid.NewGuid(), 42, Guid.NewGuid(), [],
            EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original, o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void StrategicThemeCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — an IStrategicThemeData aggregate-constructor event (fixed with a [JsonConstructor]);
        // primitives plus an enum State.
        var original = new StrategicThemeCreatedEvent(
            strategicTheme: new StrategicThemeDataStub(Guid.NewGuid(), 12, "Cloud Migration", "desc", StrategicThemeState.Active),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Should().Be(original.Key);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Description.Should().Be(original.Description);
        roundTripped.State.Should().Be(original.State);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void ProjectPortfolioCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - the Dictionary<int, Guid[]> roles collection alongside NodaTime members.
        var roles = new Dictionary<int, Guid[]>
        {
            [1] = [Guid.NewGuid()],
            [2] = [Guid.NewGuid(), Guid.NewGuid()],
        };

        var original = new ProjectPortfolioCreatedEvent(
            id: Guid.NewGuid(),
            key: 12,
            name: "Growth",
            description: "Growth portfolio",
            statusId: 1,
            roles: roles,
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 2, 1, 8, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Should().Be(original.Key);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.StatusId.Should().Be(original.StatusId);
        roundTripped.Roles.Should().BeEquivalentTo(original.Roles);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void ProjectPortfolioStatusChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - FlexibleDateRange is the only value object with an optional end date, so it is the
        // one whose round-trip is not already covered by LocalDateRange.
        var original = new ProjectPortfolioStatusChangedEvent(
            id: Guid.NewGuid(),
            key: 12,
            fromStatus: "Active",
            fromCategory: LifecycleCategory.Active,
            toStatus: "Closed",
            toCategory: LifecycleCategory.Completed,
            dateRange: new FlexibleDateRange(new LocalDate(2025, 1, 1), new LocalDate(2026, 6, 30)),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 6, 30, 17, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.FromStatus.Should().Be(original.FromStatus);
        roundTripped.FromCategory.Should().Be(original.FromCategory);
        roundTripped.ToStatus.Should().Be(original.ToStatus);
        roundTripped.ToCategory.Should().Be(original.ToCategory);
        roundTripped.DateRange.Should().NotBeNull();
        roundTripped.DateRange!.Start.Should().Be(original.DateRange!.Start);
        roundTripped.DateRange.End.Should().Be(original.DateRange.End);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void ProjectPortfolioStatusChangedEvent_WithAnOpenEndedRange_RoundTripsThroughDurableSerializer()
    {
        // Arrange - an activated portfolio has a start date and no end date yet.
        var original = new ProjectPortfolioStatusChangedEvent(
            id: Guid.NewGuid(),
            key: 12,
            fromStatus: "Proposed",
            fromCategory: LifecycleCategory.NotStarted,
            toStatus: "Active",
            toCategory: LifecycleCategory.Active,
            dateRange: new FlexibleDateRange(new LocalDate(2025, 1, 1)),
            EventActor.System,
            timestamp: Instant.FromUtc(2025, 1, 1, 9, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.DateRange.Should().NotBeNull();
        roundTripped.DateRange!.Start.Should().Be(original.DateRange!.Start);
        roundTripped.DateRange.End.Should().BeNull();
    }

    [Fact]
    public void ProgramTimelineChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - LocalDateRange value object, nullable so a cleared timeline round-trips too.
        var original = new ProgramTimelineChangedEvent(
            id: Guid.NewGuid(),
            key: 7,
            previousDateRange: null,
            dateRange: new LocalDateRange(new LocalDate(2026, 1, 5), new LocalDate(2026, 9, 30)),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 5, 10, 15, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Should().Be(original.Key);
        roundTripped.DateRange.Should().NotBeNull();
        roundTripped.DateRange!.Start.Should().Be(original.DateRange!.Start);
        roundTripped.DateRange.End.Should().Be(original.DateRange.End);
        roundTripped.PreviousDateRange.Should().BeNull();
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void StrategicInitiativeCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - a LocalDateRange and the roles collection.
        var initiativeId = Guid.NewGuid();
        var original = new StrategicInitiativeCreatedEvent(
            portfolioId: Guid.NewGuid(),
            strategicInitiativeId: initiativeId,
            key: 12,
            name: "Cloud Migration",
            description: "Move the estate.",
            status: 1,
            dateRange: new LocalDateRange(new LocalDate(2026, 3, 1), new LocalDate(2026, 12, 31)),
            roles: new Dictionary<int, Guid[]> { [1] = [Guid.NewGuid()] },
            actor: EventActor.System,
            timestamp: Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.PortfolioId.Should().Be(original.PortfolioId);
        roundTripped.StrategicInitiativeId.Should().Be(original.StrategicInitiativeId);
        roundTripped.Key.Should().Be(12);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Description.Should().Be(original.Description);
        roundTripped.Status.Should().Be(1);
        roundTripped.DateRange.Start.Should().Be(original.DateRange.Start);
        roundTripped.Roles.Should().BeEquivalentTo(original.Roles);
        roundTripped.AggregateId.Should().Be(initiativeId);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void StrategicInitiativeCreatedEvent_PayloadWrittenBefore1_1_ReadsNewFieldsAsNotRecorded()
    {
        // Arrange - a 1.0 payload, written before Key, Description and Status were added
        const string payload = """
            {
              "PortfolioId": "019f2a10-0000-7000-8000-000000000001",
              "StrategicInitiativeId": "019f2a10-0000-7000-8000-000000000002",
              "Name": "Cloud Migration",
              "DateRange": { "Start": "2026-03-01", "End": "2026-12-31" },
              "Roles": { "1": ["019f2a10-0000-7000-8000-000000000004"] },
              "Timestamp": "2026-03-01T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<StrategicInitiativeCreatedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.Key.Should().Be(0);
        restored.Description.Should().BeNull();
        restored.Status.Should().Be(0);
        restored.Name.Should().Be("Cloud Migration");
        restored.DateRange.End.Should().Be(new LocalDate(2026, 12, 31));
        restored.EventVersion.Should().Be("1.0");
    }

#pragma warning disable CS0618 // retired, but payloads written as it must still round-trip
    [Fact]
    public void StrategicInitiativeKpiCheckpointPlanChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - nested records carrying Instants, including a revision holding both ends.
        var checkpoint = new StrategicInitiativeKpiCheckpointValues(
            Guid.NewGuid(), 50, 40, Instant.FromUtc(2026, 6, 30, 0, 0), "Q2");
        var revised = checkpoint with { TargetValue = 60, AtRiskValue = null };
        var original = new StrategicInitiativeKpiCheckpointPlanChangedEvent(
            Guid.NewGuid(), 12, Guid.NewGuid(),
            added: [],
            removed: [],
            revised: [new StrategicInitiativeKpiCheckpointRevision(checkpoint, revised)],
            checkpoints: [revised],
            EventActor.System,
            Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Revised.Should().ContainSingle().Which.Should().Be(original.Revised[0]);
        roundTripped.Checkpoints.Should().Equal(original.Checkpoints);
        roundTripped.KpiId.Should().Be(original.KpiId);
    }
#pragma warning restore CS0618

    [Fact]
    public void KpiCheckpointPlanChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - nested records carrying LocalDates, including a revision holding both ends.
        var q1 = new KpiCheckpointValues(new LocalDate(2026, 3, 31), "Q1", 12, 11);
        var revised = q1 with { PlannedValue = 13, AtRiskValue = null };
        var q2 = new KpiCheckpointValues(new LocalDate(2026, 6, 30), "Q2", 15, null);
        var original = new KpiCheckpointPlanChangedEvent(
            Guid.NewGuid(), 7, "organization.team", Guid.NewGuid(),
            added: [q2],
            removed: [],
            revised: [new KpiCheckpointRevision(q1, revised)],
            plan: [revised, q2],
            EventActor.System,
            Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Added.Should().Equal(original.Added);
        roundTripped.Revised.Should().Equal(original.Revised);
        roundTripped.Plan.Should().Equal(original.Plan);
        roundTripped.SubjectType.Should().Be(original.SubjectType);
    }

#pragma warning disable CS0618 // retired, but payloads written as it must still round-trip
    [Fact]
    public void StrategicInitiativeKpiMeasurementAddedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new StrategicInitiativeKpiMeasurementAddedEvent(
            Guid.NewGuid(), 12, Guid.NewGuid(), Guid.NewGuid(), 42.5,
            Instant.FromUtc(2026, 2, 27, 0, 0), Guid.NewGuid(), "Month end.",
            EventActor.System, Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }
#pragma warning restore CS0618

    [Fact]
    public void WorkflowCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - the status collection, whose elements carry an enum and a nullable description.
        var proposedId = Guid.NewGuid();
        var doneId = Guid.NewGuid();
        var original = new WorkflowCreatedEvent(
            Guid.NewGuid(), 3, "Widget Workflow", null, "test.widget", isSystem: false, sourceWorkflowId: Guid.NewGuid(),
            statuses:
            [
                new WorkflowStatusValues(proposedId, "Proposed", null, StatusCategory.Proposed, 0, 1),
                new WorkflowStatusValues(doneId, "Done", "Finished.", StatusCategory.Done, 12, 2),
            ],
            TransitionMode.Restricted,
            [new WorkflowTransitionValues(
                Guid.NewGuid(), proposedId, doneId, [new WorkflowTransitionConditionValues(Guid.NewGuid(), TransitionConditionKind.RequiresReason)])],
            externalKey: null,
            EventActor.System,
            Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Statuses.Should().Equal(original.Statuses);
        roundTripped.SourceWorkflowId.Should().Be(original.SourceWorkflowId);
        roundTripped.Description.Should().BeNull();
        roundTripped.TransitionMode.Should().Be(TransitionMode.Restricted);
        roundTripped.Transitions.Should().BeEquivalentTo(original.Transitions);
        roundTripped.Transitions.Single().Conditions.Should().ContainSingle()
            .Which.Kind.Should().Be(TransitionConditionKind.RequiresReason);
    }

    [Fact]
    public void WorkflowCreatedEvent_PayloadWrittenBeforeConditions_ReadsAsNoConditions()
    {
        // Arrange — the 1.1 shape: transitions without conditions
        var payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 3,
              "Name": "Widget Workflow",
              "Description": null,
              "OwnerType": "test.widget",
              "IsSystem": false,
              "SourceWorkflowId": null,
              "Statuses": [],
              "TransitionMode": 1,
              "Transitions": [{ "TransitionId": "019f2a10-0000-7000-8000-000000000004", "FromStatusId": "019f2a10-0000-7000-8000-000000000005", "ToStatusId": "019f2a10-0000-7000-8000-000000000006" }],
              "Timestamp": "2026-03-01T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 1, "UserId": null, "EmployeeId": null },
              "EventVersion": "1.1"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<WorkflowCreatedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.Transitions.Should().ContainSingle().Which.Conditions.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public void WorkflowCreatedEvent_PayloadWrittenBeforeTransitions_StillDeserializes()
    {
        // Arrange — the 1.0 shape: no transition mode, no transitions
        var payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 3,
              "Name": "Widget Workflow",
              "Description": null,
              "OwnerType": "test.widget",
              "IsSystem": false,
              "SourceWorkflowId": null,
              "Statuses": [{ "StatusId": "019f2a10-0000-7000-8000-000000000002", "Name": "Proposed", "Description": null, "Category": 0, "Alias": 0, "Order": 1 }],
              "Timestamp": "2026-03-01T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 1, "UserId": null, "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<WorkflowCreatedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.TransitionMode.Should().Be(TransitionMode.AnyToAny);
        restored.Transitions.Should().BeEmpty();
        restored.Statuses.Should().ContainSingle().Which.Name.Should().Be("Proposed");
    }

    [Fact]
    public void WorkflowTransitionsChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var reason = new WorkflowTransitionConditionValues(Guid.NewGuid(), TransitionConditionKind.RequiresReason);
        var kept = new WorkflowTransitionValues(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), [reason]);
        var added = new WorkflowTransitionValues(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var removed = new WorkflowTransitionValues(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var changed = new WorkflowTransitionConditionsChange(kept.TransitionId, kept.FromStatusId, kept.ToStatusId, [], [reason]);
        var original = new WorkflowTransitionsChangedEvent(
            Guid.NewGuid(), 3, [added], [removed], [kept, added], [changed], EventActor.System, Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
        roundTripped.ConditionsChanged.Should().ContainSingle().Which.Conditions.Should().ContainSingle()
            .Which.Kind.Should().Be(TransitionConditionKind.RequiresReason);
    }

    [Fact]
    public void WorkflowTransitionsChangedEvent_PayloadWrittenBeforeConditions_ReadsAsNoConditions()
    {
        // Arrange — the 1.0 shape: no conditions on any transition, no condition changes
        var payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 3,
              "Added": [{ "TransitionId": "019f2a10-0000-7000-8000-000000000004", "FromStatusId": "019f2a10-0000-7000-8000-000000000005", "ToStatusId": "019f2a10-0000-7000-8000-000000000006" }],
              "Removed": [],
              "Transitions": [{ "TransitionId": "019f2a10-0000-7000-8000-000000000004", "FromStatusId": "019f2a10-0000-7000-8000-000000000005", "ToStatusId": "019f2a10-0000-7000-8000-000000000006" }],
              "Timestamp": "2026-03-01T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 1, "UserId": null, "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<WorkflowTransitionsChangedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.ConditionsChanged.Should().NotBeNull().And.BeEmpty();
        restored.Added.Should().ContainSingle().Which.Conditions.Should().NotBeNull().And.BeEmpty();
        restored.Transitions.Should().ContainSingle().Which.Conditions.Should().NotBeNull().And.BeEmpty();
    }

#pragma warning disable CS0618 // retired, but payloads written as it must still round-trip
    [Fact]
    public void ScoringModelCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - scales nesting their levels, decimals, and nullable weights, descriptions and scale ids.
        var scaleId = Guid.NewGuid();
        var original = new ScoringModelCreatedEvent(
            Guid.NewGuid(), 3, "WSJF", "Weighted shortest job first.",
            scales: [new ScoringScaleValues(scaleId, "Impact", 1,
                [new ScoringRatingLevelValues(Guid.NewGuid(), "High", 8.5m, 1), new ScoringRatingLevelValues(Guid.NewGuid(), "Low", 1m, 2)])],
            criteria:
            [
                new ScoringCriterionValues(Guid.NewGuid(), "Business Value", "BV", "Value delivered.", 1.25m, scaleId, 1),
                new ScoringCriterionValues(Guid.NewGuid(), "Job Size", "JS", null, null, null, 2),
            ],
            outputs: [new ScoringOutputValues(Guid.NewGuid(), "WSJF", "WSJF", "BV / JS", true, 1)],
            EventActor.System,
            Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }
#pragma warning restore CS0618

    [Fact]
    public void ScoringModelCreatedEventV2_RoundTripsThroughDurableSerializer()
    {
        // Arrange - the family and version it belongs to, a nullable source and note, and nested scale levels.
        var scaleId = Guid.NewGuid();
        var original = new ScoringModelCreatedEventV2(
            Guid.NewGuid(), 3, Guid.NewGuid(), 2, copiedFromId: Guid.NewGuid(), changeNote: "Reweighted risk.",
            scales: [new ScoringScaleValues(scaleId, "Impact", 1, [new ScoringRatingLevelValues(Guid.NewGuid(), "High", 8.5m, 1)])],
            criteria: [new ScoringCriterionValues(Guid.NewGuid(), "Business Value", "BV", null, 1.25m, scaleId, 1)],
            outputs: [new ScoringOutputValues(Guid.NewGuid(), "WSJF", "WSJF", "BV", true, 1)],
            EventActor.System,
            Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void ScoringModelFamilyCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new ScoringModelFamilyCreatedEvent(Guid.NewGuid(), 3, "WSJF", "Weighted shortest job first.",
            ScoringModelFamilyState.Archived, Guid.NewGuid(), EventActor.System, Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void ProjectScoreRecordedEventV2_WrittenBeforeVersions_ReadsWithNoVersion()
    {
        // Arrange — a 2.0 payload, from before scoring models had versions
        var original = new ProjectScoreRecordedEventV2(Guid.NewGuid(), new ProjectKey("APOLLO"), Guid.NewGuid(), Guid.NewGuid(),
            "WSJF", 3, 42m, 1, Guid.NewGuid(), EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));
        var payload = JsonNode.Parse(JsonSerializer.Serialize(original, Options))!.AsObject();
        payload.Remove(nameof(ProjectScoreRecordedEventV2.ScoringModelVersion)).Should().BeTrue();

        // Act
        var read = JsonSerializer.Deserialize<ProjectScoreRecordedEventV2>(payload.ToJsonString(), Options)!;

        // Assert
        read.ScoringModelVersion.Should().BeNull();
        read.ScoringModelName.Should().Be("WSJF");
    }

    [Fact]
    public void IntakeRequestScoreRecordedEvent_WrittenBeforeVersions_ReadsWithNoVersion()
    {
        // Arrange — a 1.0 payload, from before scoring models had versions
        var original = new IntakeRequestScoreRecordedEvent(Guid.NewGuid(), Guid.NewGuid(), 42, Guid.NewGuid(), "WSJF", 3, 4.5m, 1,
            Guid.NewGuid(), EventActor.System, Instant.FromUtc(2026, 10, 1, 8, 0, 0));
        var payload = JsonNode.Parse(JsonSerializer.Serialize(original, Options))!.AsObject();
        payload.Remove(nameof(IntakeRequestScoreRecordedEvent.ScoringModelVersion)).Should().BeTrue();

        // Act
        var read = JsonSerializer.Deserialize<IntakeRequestScoreRecordedEvent>(payload.ToJsonString(), Options)!;

        // Assert
        read.ScoringModelVersion.Should().BeNull();
        read.ScoringModelName.Should().Be("WSJF");
    }

    [Fact]
    public void ScoringModelPrimaryOutputChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - a nullable previous end.
        var original = new ScoringModelPrimaryOutputChangedEvent(
            Guid.NewGuid(), 3, previousOutputId: null, outputId: Guid.NewGuid(), EventActor.System, Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void PlanningIntervalCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - iteration records carrying an enum and a LocalDateRange, and the team and sprint collections.
        var iterationId = Guid.NewGuid();
        var original = new PlanningIntervalCreatedEvent(
            Guid.NewGuid(), 7, "PI 26.1", null,
            new LocalDateRange(new LocalDate(2026, 1, 5), new LocalDate(2026, 3, 29)),
            objectivesLocked: false,
            iterations:
            [
                new PlanningIntervalIterationValues(iterationId, "Iteration 1", IterationCategory.Development,
                    new LocalDateRange(new LocalDate(2026, 1, 5), new LocalDate(2026, 2, 1))),
            ],
            teamIds: [Guid.NewGuid()],
            sprintMappings: [new PlanningIntervalSprintMapping(iterationId, Guid.NewGuid())],
            EventActor.System,
            Instant.FromUtc(2026, 1, 2, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Iterations.Should().Equal(original.Iterations);
        roundTripped.TeamIds.Should().Equal(original.TeamIds);
        roundTripped.SprintMappings.Should().Equal(original.SprintMappings);
        roundTripped.DateRange.Should().Be(original.DateRange);
        roundTripped.Description.Should().BeNull();
    }

    [Fact]
    public void RoadmapCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - item records with an enum, a LocalDateRange and a nullable order, and color records.
        var activityId = Guid.NewGuid();
        var original = new RoadmapCreatedEvent(
            Guid.NewGuid(), 12, "Platform 2026", null,
            new LocalDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 12, 31)),
            Visibility.Public,
            RoadmapState.Active,
            managerIds: [Guid.NewGuid()],
            colors: [new RoadmapColorValues("#4096FF", "Committed", 1, true)],
            items:
            [
                new RoadmapItemValues(activityId, RoadmapItemType.Activity, "Discovery", null, null, "#4096FF",
                    new LocalDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 3, 31)), 1),
                new RoadmapItemValues(Guid.NewGuid(), RoadmapItemType.Milestone, "Beta", "Public beta", activityId, null,
                    new LocalDateRange(new LocalDate(2026, 3, 1), new LocalDate(2026, 3, 1)), null),
            ],
            EventActor.System,
            Instant.FromUtc(2026, 1, 2, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Items.Should().Equal(original.Items);
        roundTripped.Colors.Should().Equal(original.Colors);
        roundTripped.ManagerIds.Should().Equal(original.ManagerIds);
        roundTripped.DateRange.Should().Be(original.DateRange);
        roundTripped.Description.Should().BeNull();
    }

    [Fact]
    public void RoadmapOwnersChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var kept = Guid.NewGuid();
        var added = Guid.NewGuid();
        var original = new RoadmapOwnersChangedEvent(Guid.NewGuid(), 12,
            added: [added], removed: [Guid.NewGuid()], ownerIds: [kept, added],
            EventActor.System, Instant.FromUtc(2026, 11, 3, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Added.Should().Equal(original.Added);
        roundTripped.Removed.Should().Equal(original.Removed);
        roundTripped.OwnerIds.Should().Equal(original.OwnerIds);
    }

#pragma warning disable CS0618 // the retired type is exactly what is under test
    [Fact]
    public void RoadmapManagersChangedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange — the frozen 1.0 contract, from when roadmap owners were called managers.
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000021",
              "Key": 12,
              "Added": ["019f2a10-0000-7000-8000-000000000022"],
              "Removed": [],
              "ManagerIds": ["019f2a10-0000-7000-8000-000000000022", "019f2a10-0000-7000-8000-000000000023"],
              "Timestamp": "2026-10-01T08:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000024",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var read = JsonSerializer.Deserialize<RoadmapManagersChangedEvent>(payload, Options)!;

        // Assert
        read.Added.Should().Equal(Guid.Parse("019f2a10-0000-7000-8000-000000000022"));
        read.Removed.Should().BeEmpty();
        read.ManagerIds.Should().HaveCount(2);
        read.EventVersion.Should().Be("1.0");
    }
#pragma warning restore CS0618

    [Fact]
    public void EstimationScaleCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - a version record holding an ordered array of value records, a card among them.
        var original = new EstimationScaleCreatedEvent(
            Guid.NewGuid(), 4, "T-Shirt Sizes", null, true,
            new EstimationScaleVersionValues(Guid.NewGuid(), 1,
                [new EstimationScaleValueValues("S", true), new EstimationScaleValueValues("M", true), new EstimationScaleValueValues("?", false)]),
            EventActor.System,
            Instant.FromUtc(2026, 1, 2, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Version.VersionId.Should().Be(original.Version.VersionId);
        roundTripped.Version.Number.Should().Be(1);
        roundTripped.Version.Values.Should().Equal(original.Version.Values);
        roundTripped.IsActive.Should().BeTrue();
        roundTripped.Description.Should().BeNull();
    }

    [Fact]
    public void EstimationScaleVersionPublishedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - the new version and the previous one's id and number.
        var original = new EstimationScaleVersionPublishedEvent(
            Guid.NewGuid(), 4,
            new EstimationScaleVersionValues(Guid.NewGuid(), 2,
                [new EstimationScaleValueValues("Small", true), new EstimationScaleValueValues("Large", true), new EstimationScaleValueValues("☕", false)]),
            Guid.NewGuid(), 1,
            EventActor.System,
            Instant.FromUtc(2026, 1, 3, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Version.VersionId.Should().Be(original.Version.VersionId);
        roundTripped.Version.Number.Should().Be(2);
        roundTripped.Version.Values.Should().Equal(original.Version.Values);
        roundTripped.PreviousVersionId.Should().Be(original.PreviousVersionId);
        roundTripped.PreviousVersionNumber.Should().Be(1);
    }

    [Fact]
    public void RoadmapItemDatesChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - a collection of change records carrying both ends as LocalDateRanges.
        var original = new RoadmapItemDatesChangedEvent(
            Guid.NewGuid(), 12,
            changes:
            [
                new RoadmapItemDateChange(Guid.NewGuid(), RoadmapItemType.Timebox,
                    new LocalDateRange(new LocalDate(2026, 2, 1), new LocalDate(2026, 2, 14)),
                    new LocalDateRange(new LocalDate(2026, 2, 8), new LocalDate(2026, 2, 21))),
                new RoadmapItemDateChange(Guid.NewGuid(), RoadmapItemType.Activity,
                    new LocalDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 2, 14)),
                    new LocalDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 2, 21))),
            ],
            EventActor.System,
            Instant.FromUtc(2026, 1, 2, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Changes.Should().Equal(original.Changes);
    }

    [Fact]
    public void RoadmapItemDetailsUpdatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - a nullable color at both ends, and the replaced details as a record.
        var original = new RoadmapItemDetailsUpdatedEvent(
            Guid.NewGuid(), 12, Guid.NewGuid(), RoadmapItemType.Activity, "Discovery", null, null,
            new RoadmapItemDetails("Research", "Early research", "#4096FF"),
            EventActor.System,
            Instant.FromUtc(2026, 1, 2, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void PlanningIntervalObjectiveStatusChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - nullable Instants at both ends.
        var original = new PlanningIntervalObjectiveStatusChangedEvent(
            Guid.NewGuid(), 31, ObjectiveStatus.Completed, ObjectiveStatus.InProgress,
            previousClosedDate: Instant.FromUtc(2026, 2, 27, 16, 30), closedDate: null,
            EventActor.System, Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void PlanningIntervalObjectiveCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - nullable LocalDates, a nullable Instant and a fractional progress.
        var original = new PlanningIntervalObjectiveCreatedEvent(
            Guid.NewGuid(), 31, Guid.NewGuid(), Guid.NewGuid(), "Ship the thing", "Because.",
            PlanningIntervalObjectiveType.Team, ObjectiveStatus.Completed, 62.5, isStretch: true,
            new LocalDate(2026, 1, 12), targetDate: null, Instant.FromUtc(2026, 2, 27, 16, 30), order: 2,
            EventActor.System, Instant.FromUtc(2026, 3, 1, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void RiskCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - the ROAM grades, a follow-up LocalDate and optional people.
        var original = new RiskCreatedEvent(
            Guid.NewGuid(), 14, "Vendor slip", null, Guid.NewGuid(), Instant.FromUtc(2026, 2, 1, 9, 0), Guid.NewGuid(),
            RiskStatus.Open, RiskCategory.Owned, RiskGrade.High, RiskGrade.Medium, assigneeId: null,
            new LocalDate(2026, 2, 8), "Escalated", closedDate: null,
            EventActor.System, Instant.FromUtc(2026, 2, 1, 9, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void TeamDetailsUpdatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — the TeamCode value object appears both on the event and inside the nested Previous record.
        var original = new TeamDetailsUpdatedEvent(
            id: Guid.NewGuid(),
            key: 42,
            code: new TeamCode("BOR"),
            name: "Borealis",
            description: null,
            previous: new TeamDetails(new TeamCode("ATL"), "Atlas", "The first team."),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Should().Be(42);
        roundTripped.Code.Should().Be(original.Code);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Description.Should().BeNull();
        roundTripped.Previous.Should().Be(original.Previous);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void TeamMemberRolesChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — three Guid collections, one of them empty
        var original = new TeamMemberRolesChangedEvent(
            id: Guid.NewGuid(),
            key: 42,
            employeeId: Guid.NewGuid(),
            addedRoleIds: [Guid.NewGuid()],
            removedRoleIds: [],
            roleIds: [Guid.NewGuid(), Guid.NewGuid()],
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void EmployeeAllocationsChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — one allocation open-ended with no role, the other closed with one, and an empty collection
        var teamId = Guid.NewGuid();
        var added = new EmployeeAllocationDetails(teamId, RoleId: null, new LocalDate(2027, 1, 1), End: null, Percent: 60);
        var kept = new EmployeeAllocationDetails(Guid.NewGuid(), Guid.NewGuid(), new LocalDate(2027, 2, 1), new LocalDate(2027, 2, 7), 40);
        var original = new EmployeeAllocationsChangedEvent(
            id: Guid.NewGuid(),
            added: [added],
            removed: [],
            allocations: [added, kept],
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 10, 12, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void EmployeeTimeAwayRecordedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new EmployeeTimeAwayRecordedEvent(
            id: Guid.NewGuid(),
            timeAwayId: Guid.NewGuid(),
            start: new LocalDate(2027, 2, 1),
            end: new LocalDate(2027, 2, 7),
            percentAway: 50,
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 10, 13, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void EmployeeTimeAwayChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new EmployeeTimeAwayChangedEvent(
            id: Guid.NewGuid(),
            timeAwayId: Guid.NewGuid(),
            start: new LocalDate(2027, 2, 2),
            end: new LocalDate(2027, 2, 8),
            percentAway: 50,
            previousStart: new LocalDate(2027, 2, 1),
            previousEnd: new LocalDate(2027, 2, 7),
            previousPercentAway: 100,
            reasonChanged: true,
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 10, 13, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void EmployeeTimeAwayRemovedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new EmployeeTimeAwayRemovedEvent(
            id: Guid.NewGuid(),
            timeAwayId: Guid.NewGuid(),
            start: new LocalDate(2027, 2, 1),
            end: new LocalDate(2027, 2, 7),
            percentAway: 100,
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 10, 13, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Should().BeEquivalentTo(original);
    }

    [Theory]
    [InlineData(typeof(EmployeeTimeAwayRecordedEvent))]
    [InlineData(typeof(EmployeeTimeAwayChangedEvent))]
    [InlineData(typeof(EmployeeTimeAwayRemovedEvent))]
    public void EmployeeTimeAwayEvents_CarryNoReason(Type eventType)
    {
        // Arrange — why someone is away is shown to fewer people than can read an employee's activity
        var payloadTypes = eventType.GetProperties().Select(p => p.PropertyType);

        // Act
        var carriesTheReason = payloadTypes.Any(t => (Nullable.GetUnderlyingType(t) ?? t) == typeof(TimeAwayReason));

        // Assert
        carriesTheReason.Should().BeFalse();
    }

    [Fact]
    public void TeamMembershipDatesChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — one range open-ended, the other closed
        var original = new TeamMembershipDatesChangedEvent(
            id: Guid.NewGuid(),
            key: 42,
            parentTeamId: Guid.NewGuid(),
            dateRange: new FlexibleDateRange(new LocalDate(2025, 1, 1), new LocalDate(2026, 6, 30)),
            previousDateRange: new FlexibleDateRange(new LocalDate(2025, 1, 1)),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.DateRange.Should().Be(original.DateRange);
        roundTripped.PreviousDateRange.Should().Be(original.PreviousDateRange);
        roundTripped.ParentTeamId.Should().Be(original.ParentTeamId);
    }

    [Fact]
    public void TeamOperatingModelSetEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — the nested settings record carries two enums
        var original = new TeamOperatingModelSetEvent(
            id: Guid.NewGuid(),
            key: 42,
            period: new FlexibleDateRange(new LocalDate(2026, 1, 1)),
            settings: new TeamOperatingModelSettings(Methodology.Kanban, SizingMethod.Size, "America/Chicago", 2, WorkingWeek.MondayToFriday.Days, null, 2, new LocalDate(2026, 1, 5)),
            supersededPeriod: new FlexibleDateRange(new LocalDate(2025, 1, 1), new LocalDate(2025, 12, 31)),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Period.Should().Be(original.Period);
        roundTripped.Settings.Should().Be(original.Settings);
        roundTripped.SupersededPeriod.Should().Be(original.SupersededPeriod);
    }

    [Fact]
    public void TeamOperatingModelSetEvent_PayloadWrittenBeforeCadences_StillDeserializes()
    {
        // Arrange — the 1.2 shape: holiday calendar, no cadence
        var payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 42,
              "Period": { "Start": "2026-01-01", "End": null },
              "Settings": { "Methodology": 2, "SizingMethod": 2, "TimeZone": "UTC", "CommitmentGraceDays": 1, "WorkingDays": [1, 2, 3, 4, 5], "HolidayCalendarId": null },
              "SupersededPeriod": null,
              "Timestamp": "2026-10-14T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 1, "UserId": "11111111-1111-1111-1111-111111111111", "EmployeeId": null },
              "EventVersion": "1.2"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<TeamOperatingModelSetEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.Settings.Should().Be(new TeamOperatingModelSettings(Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday.Days));
        restored.Settings.CadenceWeeks.Should().BeNull();
        restored.Settings.CadenceAnchor.Should().BeNull();
        restored.EventVersion.Should().Be("1.2");
    }

    [Fact]
    public void TeamOperatingModelCorrectedEvent_PayloadWrittenBeforeHolidayCalendars_StillDeserializes()
    {
        // Arrange — the 1.1 shape, which the working-days backfill writes: working days, no holiday calendar
        var payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 42,
              "Period": { "Start": "2026-01-01", "End": null },
              "Settings": { "Methodology": 1, "SizingMethod": 1, "TimeZone": "UTC", "CommitmentGraceDays": 1, "WorkingDays": [1, 2, 3, 4, 5] },
              "Previous": { "Methodology": 1, "SizingMethod": 1, "TimeZone": "UTC", "CommitmentGraceDays": 1, "WorkingDays": null },
              "Timestamp": "2026-10-08T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 1, "UserId": "11111111-1111-1111-1111-111111111111", "EmployeeId": null },
              "EventVersion": "1.1"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<TeamOperatingModelCorrectedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.Settings.Should().Be(new TeamOperatingModelSettings(Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday.Days));
        restored.Settings.HolidayCalendarId.Should().BeNull();
        restored.Previous.WorkingDays.Should().BeNull();
        restored.EventVersion.Should().Be("1.1");
    }

    [Fact]
    public void TeamOperatingModelSetEvent_PayloadWrittenBeforeWorkingDays_StillDeserializes()
    {
        // Arrange
        var payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 42,
              "Period": { "Start": "2026-01-01", "End": null },
              "Settings": { "Methodology": 2, "SizingMethod": 4, "TimeZone": "America/Chicago", "CommitmentGraceDays": 2 },
              "SupersededPeriod": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<TeamOperatingModelSetEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.Settings.Should().Be(new TeamOperatingModelSettings(Methodology.Kanban, SizingMethod.Size, "America/Chicago", 2));
        restored.Settings.WorkingDays.Should().BeNull();
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void TeamOperatingModelCorrectedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new TeamOperatingModelCorrectedEvent(
            id: Guid.NewGuid(),
            key: 42,
            period: new FlexibleDateRange(new LocalDate(2025, 1, 1), new LocalDate(2025, 12, 31)),
            settings: new TeamOperatingModelSettings(Methodology.Scrum, SizingMethod.Effort, "Europe/London", 1, WorkingWeek.MondayToFriday.Days),
            previous: new TeamOperatingModelSettings(Methodology.Scrum, SizingMethod.Count, "UTC", 0, WorkingWeek.MondayToFriday.Days),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Period.Should().Be(original.Period);
        roundTripped.Settings.Should().Be(original.Settings);
        roundTripped.Previous.Should().Be(original.Previous);
    }

    [Fact]
    public void TeamOfTeamsOperatingModelSetEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new TeamOfTeamsOperatingModelSetEvent(
            id: Guid.NewGuid(),
            key: 42,
            period: new FlexibleDateRange(new LocalDate(2026, 1, 1)),
            settings: new TeamOfTeamsOperatingModelSettings("America/Chicago"),
            supersededPeriod: new FlexibleDateRange(new LocalDate(2025, 1, 1), new LocalDate(2025, 12, 31)),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Period.Should().Be(original.Period);
        roundTripped.Settings.Should().Be(original.Settings);
        roundTripped.SupersededPeriod.Should().Be(original.SupersededPeriod);
    }

    [Fact]
    public void TeamOfTeamsOperatingModelCorrectedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new TeamOfTeamsOperatingModelCorrectedEvent(
            id: Guid.NewGuid(),
            key: 42,
            period: new FlexibleDateRange(new LocalDate(2025, 1, 1), new LocalDate(2025, 12, 31)),
            settings: new TeamOfTeamsOperatingModelSettings("Europe/London"),
            previous: new TeamOfTeamsOperatingModelSettings("UTC"),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Period.Should().Be(original.Period);
        roundTripped.Settings.Should().Be(original.Settings);
        roundTripped.Previous.Should().Be(original.Previous);
    }

    [Fact]
    public void TeamOfTeamsOperatingModelRemovedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new TeamOfTeamsOperatingModelRemovedEvent(
            id: Guid.NewGuid(),
            key: 42,
            period: new FlexibleDateRange(new LocalDate(2026, 1, 1)),
            settings: new TeamOfTeamsOperatingModelSettings("Asia/Tokyo"),
            reinstatedPeriod: new FlexibleDateRange(new LocalDate(2025, 1, 1)),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Period.Should().Be(original.Period);
        roundTripped.Settings.Should().Be(original.Settings);
        roundTripped.ReinstatedPeriod.Should().Be(original.ReinstatedPeriod);
    }

    [Fact]
    public void IncidentStatusChangedEvent_RoundTripsTheReason()
    {
        // Arrange
        var original = new IncidentStatusChangedEvent(
            Guid.NewGuid(), 42,
            Guid.NewGuid(), StatusCategory.Active, ProductStatusAlias.Open,
            Guid.NewGuid(), StatusCategory.Removed, ProductStatusAlias.Canceled,
            EventActor.System, Instant.FromUtc(2026, 9, 7, 12, 0),
            fromStartedAt: null, toStartedAt: null, fromRecoveredAt: null, toRecoveredAt: null,
            reason: "Duplicate");

        // Act
        var restored = RoundTrip(original);

        // Assert
        restored.Reason.Should().Be("Duplicate");
        restored.EventVersion.Should().Be("1.1");
    }

    [Fact]
    public void IncidentStatusChangedEvent_PayloadWrittenBefore1_1_ReadsWithNoReason()
    {
        // Arrange — a 1.0 payload, written before the reason was recorded
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 42,
              "FromStatusId": "019f2a10-0000-7000-8000-000000000002",
              "FromCategory": 1,
              "FromAlias": 30,
              "ToStatusId": "019f2a10-0000-7000-8000-000000000004",
              "ToCategory": 3,
              "ToAlias": 32,
              "FromStartedAt": "2026-09-07T11:30:00Z",
              "ToStartedAt": "2026-09-07T11:30:00Z",
              "FromRecoveredAt": null,
              "ToRecoveredAt": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<IncidentStatusChangedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.Reason.Should().BeNull();
        restored.Key.Should().Be(42);
        restored.ToAlias.Should().Be(ProductStatusAlias.Canceled);
        restored.ToStartedAt.Should().Be(Instant.FromUtc(2026, 9, 7, 11, 30));
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void TeamDeactivatedEvent_PayloadWrittenBefore1_1_ReadsKeyAndCodeAsNotRecorded()
    {
        // Arrange - a 1.0 payload, written before Key and Code were added
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "InactiveDate": "2026-09-30",
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<TeamDeactivatedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.Key.Should().Be(0);
        restored.Code.Should().BeNull();
        restored.InactiveDate.Should().Be(new LocalDate(2026, 9, 30));
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void TeamActivatedEvent_RoundTripsKeyAndCode()
    {
        // Arrange
        var original = new TeamActivatedEvent(Guid.NewGuid(), 42, new TeamCode("ATL"), EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Key.Should().Be(42);
        roundTripped.Code.Should().Be(new TeamCode("ATL"));
        roundTripped.EventVersion.Should().Be("1.1");
    }

    [Fact]
    public void IterationDateRangeChangedEventV2_RoundTripsBothEnds()
    {
        // Arrange — an open-ended range on one side, so a null date inside the value object is covered.
        var original = new IterationDateRangeChangedEventV2(
            Guid.NewGuid(),
            7,
            new IterationDateRange(new LocalDate(2026, 1, 1), null),
            new IterationDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 1, 14)),
            EventActor.System,
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Key.Should().Be(7);
        roundTripped.PreviousDateRange.Should().Be(original.PreviousDateRange);
        roundTripped.PreviousDateRange.End.Should().BeNull();
        roundTripped.DateRange.Should().Be(original.DateRange);
    }

    [Fact]
    public void SprintActualDatesCorrectedEvent_RoundTripsBothEnds()
    {
        // Arrange — nulls on both sides, so "takes the default" survives the round trip
        var original = new SprintActualDatesCorrectedEvent(
            Guid.NewGuid(),
            7,
            new SprintActualDates(null, Instant.FromUtc(2026, 9, 28, 14, 0)),
            new SprintActualDates(Instant.FromUtc(2026, 9, 14, 15, 0), null),
            EventActor.System,
            Instant.FromUtc(2026, 10, 2, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Key.Should().Be(7);
        roundTripped.Previous.Should().Be(original.Previous);
        roundTripped.Current.Should().Be(original.Current);
    }

    [Fact]
    public void WorkIterationDateRangeChangedEventV2_RoundTripsBothEnds()
    {
        // Arrange
#pragma warning disable CS0618 // retired, but payloads written as it must still round-trip
        var original = new WorkIterationDateRangeChangedEventV2(
            Guid.NewGuid(),
            7,
            new IterationDateRange(new LocalDate(2026, 1, 1), new LocalDate(2026, 1, 14)),
            new IterationDateRange(new LocalDate(2026, 1, 5), new LocalDate(2026, 1, 16)),
            EventActor.System,
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));
#pragma warning restore CS0618

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.PreviousDateRange.Should().Be(original.PreviousDateRange);
        roundTripped.DateRange.Should().Be(original.DateRange);
        roundTripped.EventVersion.Should().Be("2.0");
    }

    // The first generation serialized every public getter of the old value object, so its payloads carry
    // EffectiveStart, EffectiveEnd and Days beside the instants. They must still bind.
    private const string IterationDateRangeV1Json =
        """{ "Start": "2026-01-05T00:00:00Z", "End": "2026-01-16T00:00:00Z", "EffectiveStart": "2026-01-05T00:00:00Z", "EffectiveEnd": "2026-01-16T00:00:00Z", "Days": 12 }""";

    [Fact]
    public void IterationCreatedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange
        var payload = $$"""
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 7,
              "Name": "Sprint 7",
              "Type": 2,
              "State": 2,
              "DateRange": {{IterationDateRangeV1Json}},
              "TeamId": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<IterationCreatedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Key.Should().Be(7);
        restored.DateRange.Start.Should().Be(Instant.FromUtc(2026, 1, 5, 0, 0));
        restored.DateRange.ToIterationDateRange().Should().Be(new IterationDateRange(new LocalDate(2026, 1, 5), new LocalDate(2026, 1, 16)));
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void IterationDateRangeChangedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange
        var payload = $$"""
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 7,
              "PreviousDateRange": { "Start": "2026-01-01T00:00:00Z", "End": null, "EffectiveStart": "2026-01-01T00:00:00Z", "EffectiveEnd": "9999-12-31T23:59:59.999999999Z", "Days": 2916000 },
              "DateRange": {{IterationDateRangeV1Json}},
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<IterationDateRangeChangedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.PreviousDateRange.End.Should().BeNull();
        restored.PreviousDateRange.ToIterationDateRange().Should().Be(new IterationDateRange(new LocalDate(2026, 1, 1), null));
        restored.DateRange.End.Should().Be(Instant.FromUtc(2026, 1, 16, 0, 0));
    }

    [Fact]
    public void WorkIterationDateRangeChangedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange
        var payload = $$"""
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 7,
              "PreviousDateRange": {{IterationDateRangeV1Json}},
              "DateRange": {{IterationDateRangeV1Json}},
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<WorkIterationDateRangeChangedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.DateRange.Start.Should().Be(Instant.FromUtc(2026, 1, 5, 0, 0));
        restored.DateRange.End.Should().Be(Instant.FromUtc(2026, 1, 16, 0, 0));
    }

    [Fact]
    public void IterationBaselinedEventV3_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new IterationBaselinedEventV3(
            Guid.NewGuid(),
            7,
            "Sprint 7",
            IterationType.Sprint,
            new IterationDateRange(new LocalDate(2026, 1, 5), new LocalDate(2026, 1, 16)),
            Guid.NewGuid(),
            recordCreatedOn: Instant.FromUtc(2025, 12, 20, 8, 0),
            recordCreatedById: null,
            timestamp: Instant.FromUtc(2026, 9, 7, 12, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.EventId.Should().Be(original.EventId);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.DateRange.Should().Be(original.DateRange);
        roundTripped.TeamId.Should().Be(original.TeamId);
        roundTripped.RecordCreatedOn.Should().Be(original.RecordCreatedOn);
        roundTripped.EventVersion.Should().Be("3.0");
    }

    [Fact]
    public void IterationBaselinedEventV2_RoundTripsThroughDurableSerializer()
    {
        // Arrange
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var original = new IterationBaselinedEventV2(
            Guid.NewGuid(),
            7,
            "Sprint 7",
            IterationType.Sprint,
            IterationState.Completed,
            new IterationDateRange(new LocalDate(2026, 1, 5), new LocalDate(2026, 1, 16)),
            Guid.NewGuid(),
            recordCreatedOn: Instant.FromUtc(2025, 12, 20, 8, 0),
            recordCreatedById: null,
            timestamp: Instant.FromUtc(2026, 9, 7, 12, 0));
#pragma warning restore CS0618

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.EventId.Should().Be(original.EventId);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.State.Should().Be(original.State);
        roundTripped.DateRange.Should().Be(original.DateRange);
        roundTripped.TeamId.Should().Be(original.TeamId);
        roundTripped.RecordCreatedOn.Should().Be(original.RecordCreatedOn);
        roundTripped.EventVersion.Should().Be("2.0");
    }

    [Fact]
    public void IterationBaselinedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange
        var payload = $$"""
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 7,
              "Name": "Sprint 7",
              "Type": 2,
              "State": 3,
              "DateRange": {{IterationDateRangeV1Json}},
              "TeamId": "019f2a10-0000-7000-8000-000000000002",
              "RecordCreatedOn": "2025-12-20T08:00:00Z",
              "RecordCreatedById": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": null, "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<IterationBaselinedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Name.Should().Be("Sprint 7");
        restored.DateRange.End.Should().Be(Instant.FromUtc(2026, 1, 16, 0, 0));
        restored.RecordCreatedOn.Should().Be(Instant.FromUtc(2025, 12, 20, 8, 0));
    }

    [Fact]
    public void IterationDetailsUpdatedEvent_RoundTripsThePreviousDetails()
    {
        // Arrange
        var original = new IterationDetailsUpdatedEvent(
            Guid.NewGuid(), 7, "Sprint 7a", IterationType.Sprint, new IterationDetails("Sprint 7", IterationType.Iteration),
            EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Name.Should().Be("Sprint 7a");
        roundTripped.Type.Should().Be(IterationType.Sprint);
        roundTripped.Previous.Should().Be(original.Previous);
    }

    [Fact]
    public void IterationUpdatedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange - the frozen whole-record contract; its enums were written as numbers
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 7,
              "Name": "Sprint 7",
              "Type": 2,
              "State": 2,
              "DateRange": { "Start": "2026-01-01T00:00:00Z", "End": "2026-01-14T00:00:00Z" },
              "TeamId": "019f2a10-0000-7000-8000-000000000002",
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<IterationUpdatedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Key.Should().Be(7);
        restored.Type.Should().Be(IterationType.Sprint);
        restored.State.Should().Be(IterationState.Active);
        restored.DateRange.End.Should().Be(Instant.FromUtc(2026, 1, 14, 0, 0));
        restored.TeamId.Should().Be(Guid.Parse("019f2a10-0000-7000-8000-000000000002"));
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void WorkIterationUpdatedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange - the frozen whole-record contract, which never carried Key
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Name": "Sprint 7",
              "Type": 1,
              "State": 3,
              "DateRange": { "Start": "2026-01-01T00:00:00Z", "End": null },
              "TeamId": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<WorkIterationUpdatedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Name.Should().Be("Sprint 7");
        restored.Type.Should().Be(IterationType.Iteration);
        restored.State.Should().Be(IterationState.Future);
        restored.DateRange.End.Should().BeNull();
        restored.TeamId.Should().BeNull();
        restored.EventVersion.Should().Be("1.0");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StrategicThemeDetailsUpdatedEvent_RoundTripsThePreviousDetails(bool recorded)
    {
        // Arrange
        var original = new StrategicThemeDetailsUpdatedEvent(
            Guid.NewGuid(), 7, "Cloud Migration", "Move every workload off the data centre.",
            recorded ? new StrategicThemeDetails("Cloud", "Move workloads.") : null,
            EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Key.Should().Be(7);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Description.Should().Be(original.Description);
        roundTripped.Previous.Should().Be(original.Previous);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EnvironmentDetailsUpdatedEvent_RoundTripsThePreviousDetails(bool recorded)
    {
        // Arrange
        var original = new EnvironmentDetailsUpdatedEvent(
            Guid.NewGuid(), 7, "Production EU", 5,
            recorded ? new EnvironmentDetails("prod-eu", 2) : null,
            EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Key.Should().Be(7);
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.RingOrder.Should().Be(original.RingOrder);
        roundTripped.Previous.Should().Be(original.Previous);
    }

    [Fact]
    public void StrategicThemeUpdatedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange - the frozen whole-record contract; its State was written as a number
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Name": "Cloud Migration",
              "Description": "Move every workload off the data centre.",
              "State": 2,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<StrategicThemeUpdatedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Name.Should().Be("Cloud Migration");
        restored.Description.Should().Be("Move every workload off the data centre.");
        restored.State.Should().Be(StrategicThemeState.Active);
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void TeamUpdatedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange - the frozen whole-record contract, as it was written before TeamDetailsUpdatedEvent replaced it
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Code": "ATLAS",
              "Name": "Atlas",
              "Description": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<TeamUpdatedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Code.Value.Should().Be("ATLAS");
        restored.Name.Should().Be("Atlas");
        restored.Description.Should().BeNull();
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void ProjectReparentedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange - the frozen V1 contract, as it was written before V2 replaced it. Nothing raises V1 any
        // more, so only a stored payload can prove the retired type still reads what it once wrote.
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": "ATLAS",
              "Name": "Atlas",
              "PortfolioId": "019f2a10-0000-7000-8000-000000000002",
              "ProgramId": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<ProjectReparentedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Name.Should().Be("Atlas");
        restored.Key.Value.Should().Be("ATLAS");
        restored.ProgramId.Should().BeNull();
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void ProductLinkedExternallyEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange - the frozen V1 contract, including the Description V2 dropped and an unlink's null link
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 42,
              "Name": "Checkout",
              "Description": null,
              "ExternalId": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<ProductLinkedExternallyEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Name.Should().Be("Checkout");
        restored.Key.Should().Be(42);
        restored.Description.Should().BeNull();
        restored.ExternalId.Should().BeNull();
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void ProductLifecycleChangedEvent_PayloadWrittenBeforeItWasSuperseded_StillDeserializes()
    {
        // Arrange - the frozen V1 contract; its enums were written as numbers, so a renumbering would misread it
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": 42,
              "Name": "Checkout",
              "FromStatusId": "019f2a10-0000-7000-8000-000000000004",
              "FromCategory": 1,
              "FromAlias": 1,
              "ToStatusId": "019f2a10-0000-7000-8000-000000000005",
              "ToCategory": 2,
              "ToAlias": 3,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
#pragma warning disable CS0618 // the retired type is exactly what is under test
        var restored = JsonSerializer.Deserialize<ProductLifecycleChangedEvent>(payload, Options);
#pragma warning restore CS0618

        // Assert
        restored.Should().NotBeNull();
        restored!.Name.Should().Be("Checkout");
        restored.FromCategory.Should().Be(StatusCategory.Active);
        restored.FromAlias.Should().Be(ProductStatusAlias.Active);
        restored.ToCategory.Should().Be(StatusCategory.Done);
        restored.ToAlias.Should().Be(ProductStatusAlias.Retired);
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void StrategicThemeArchivedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new StrategicThemeArchivedEvent(Guid.NewGuid(), EventActor.System, Instant.FromUtc(2026, 9, 12, 9, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
        roundTripped.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void ProjectDetailsUpdatedEvent_PayloadWrittenBeforePreviousWasAdded_ReadsAsNotRecorded()
    {
        // Arrange - a 1.1 payload, written before the event carried the details it replaced
        const string payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000001",
              "Key": "ATLAS",
              "Name": "Atlas",
              "Description": "Atlas description",
              "ExpenditureCategoryId": 3,
              "BusinessCase": null,
              "ExpectedBenefits": null,
              "Timestamp": "2026-09-07T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000003",
              "Actor": { "Kind": 0, "UserId": "user-42", "EmployeeId": null },
              "EventVersion": "1.1"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<ProjectDetailsUpdatedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.Name.Should().Be("Atlas");
        restored.Previous.Should().BeNull("a 1.1 payload did not record the details it replaced");
        restored.EventVersion.Should().Be("1.1", "the stored version says which shape the payload was written in");
    }

    [Fact]
    public void ProjectDetailsUpdatedEvent_RoundTripsAPreviousBusinessCaseThatWasEmpty()
    {
        // Arrange - the case the grouped Previous exists for: a null inside it is a real value
        var original = new ProjectDetailsUpdatedEvent(
            id: Guid.NewGuid(),
            key: new ProjectKey("ATLAS"),
            name: "Atlas",
            description: "Atlas description",
            expenditureCategoryId: 3,
            businessCase: "Consolidates three regional trackers.",
            expectedBenefits: null,
            previous: new ProjectDetails("Atlas", "Atlas description", 3, null, null),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 9, 10, 9, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Previous.Should().Be(original.Previous);
        roundTripped.BusinessCase.Should().Be(original.BusinessCase);
        roundTripped.EventVersion.Should().Be("1.2");
    }

    [Fact]
    public void ProjectReparentedEventV2_RoundTripsThroughDurableSerializer()
    {
        // Arrange
        var original = new ProjectReparentedEventV2(
            id: Guid.NewGuid(),
            key: new ProjectKey("ATLAS"),
            portfolioId: Guid.NewGuid(),
            previousProgramId: Guid.NewGuid(),
            programId: Guid.NewGuid(),
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 9, 10, 9, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Key.Value.Should().Be(original.Key.Value);
        roundTripped.PortfolioId.Should().Be(original.PortfolioId);
        roundTripped.PreviousProgramId.Should().Be(original.PreviousProgramId);
        roundTripped.ProgramId.Should().Be(original.ProgramId);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
        roundTripped.EventVersion.Should().Be("2.0", "a type's generation and its version's major must agree");
    }

    [Fact]
    public void ProjectRolesChangedEventV2_RoundTripsThroughDurableSerializer()
    {
        // Arrange - the change as positional records, alongside the roster in the Created events' encoding.
        var arriving = Guid.NewGuid();
        var leaving = Guid.NewGuid();
        var original = new ProjectRolesChangedEventV2(
            id: Guid.NewGuid(),
            key: new ProjectKey("ATLAS"),
            added: [new RoleAssignmentChange(2, arriving)],
            removed: [new RoleAssignmentChange(3, leaving)],
            roles: new Dictionary<int, Guid[]> { [2] = [arriving] },
            EventActor.System,
            timestamp: Instant.FromUtc(2026, 9, 10, 9, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Added.Should().Equal(original.Added);
        roundTripped.Removed.Should().Equal(original.Removed);
        roundTripped.Roles.Should().BeEquivalentTo(original.Roles);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void PersonalAccessTokenExpirationChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — two Instants in the payload, beside the one every event carries.
        var original = new PersonalAccessTokenExpirationChangedEvent(
            Guid.NewGuid(),
            Guid.NewGuid().ToString(),
            Instant.FromUtc(2026, 3, 1, 0, 0, 0),
            Instant.FromUtc(2026, 6, 1, 0, 0, 0),
            EventActor.User("user-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.UserId.Should().Be(original.UserId);
        roundTripped.PreviousExpiresAt.Should().Be(original.PreviousExpiresAt);
        roundTripped.ExpiresAt.Should().Be(original.ExpiresAt);
    }

    [Fact]
    public void OidcProviderCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — an enum and nested records holding string arrays, one of them null.
        var original = new OidcProviderCreatedEvent(
            Guid.NewGuid(),
            "acme-okta",
            "Acme Okta",
            OidcProviderType.GenericOidc,
            new OidcProviderConfiguration("https://acme.example", "client-1", "api://client-1", ["openid", "profile"], null, 60),
            new OidcProviderRegistrationPolicy(true, false, "role-1"),
            true,
            EventActor.User("admin-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Label.Should().Be(original.Label);
        roundTripped.ProviderType.Should().Be(original.ProviderType);
        roundTripped.Configuration.IsEquivalentTo(original.Configuration).Should().BeTrue();
        roundTripped.Configuration.AllowedTenantIds.Should().BeNull();
        roundTripped.RegistrationPolicy.Should().Be(original.RegistrationPolicy);
        roundTripped.IsEnabled.Should().BeTrue();
    }

    [Fact]
    public void OidcProviderConfigurationChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — both ends as nested records with arrays.
        var original = new OidcProviderConfigurationChangedEvent(
            Guid.NewGuid(),
            new OidcProviderConfiguration("https://login.example", "client-1", "client-1", ["openid"], ["tenant-1", "tenant-2"], 120),
            new OidcProviderConfiguration("https://login.example", "client-1", "client-1", ["openid"], ["tenant-1"], 60),
            EventActor.User("admin-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Configuration.AllowedTenantIds.Should().Equal(original.Configuration.AllowedTenantIds);
        roundTripped.Configuration.ClockSkewSeconds.Should().Be(120);
        roundTripped.Previous.AllowedTenantIds.Should().Equal(original.Previous.AllowedTenantIds);
    }

    [Fact]
    public void ConnectionConfigurationChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — arrays of records whose values can be null.
        var original = new ConnectionConfigurationChangedEvent(
            Guid.NewGuid(),
            [new ConnectionSetting("TenantId", "tenant-1"), new ConnectionSetting("AllUsersGroupObjectId", "group-1")],
            [new ConnectionSetting("TenantId", "tenant-1"), new ConnectionSetting("AllUsersGroupObjectId", null)],
            EventActor.User("admin-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Settings.Should().Equal(original.Settings);
        roundTripped.Previous.Should().Equal(original.Previous);
    }

    [Fact]
    public void ConnectionCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — an enum, a nullable description and an array of records.
        var original = new ConnectionCreatedEvent(
            Guid.NewGuid(),
            "Boards",
            null,
            Connector.AzureDevOps,
            true,
            [new ConnectionSetting("Organization", "acme")],
            EventActor.User("admin-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Name.Should().Be(original.Name);
        roundTripped.Description.Should().BeNull();
        roundTripped.Connector.Should().Be(Connector.AzureDevOps);
        roundTripped.Settings.Should().Equal(original.Settings);
    }

    [Fact]
    public void ExternalIdentityMappingCreatedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — two enums and a nullable employee id.
        var original = new ExternalIdentityMappingCreatedEvent(
            Guid.NewGuid(),
            Connector.AzureDevOps,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ExternalIdentityMappingStatus.AutoMatched,
            EventActor.System,
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Connector.Should().Be(Connector.AzureDevOps);
        roundTripped.ConnectionId.Should().Be(original.ConnectionId);
        roundTripped.EmployeeId.Should().Be(original.EmployeeId);
        roundTripped.Status.Should().Be(ExternalIdentityMappingStatus.AutoMatched);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void ExternalIdentityMappingSystemAssignedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — an enum and the outside system's own id.
        var original = new ExternalIdentityMappingSystemAssignedEvent(
            Guid.NewGuid(),
            Connector.AzureDevOps,
            "0b6e2f4a-91c3-4d58-a7e0-3f8c1d2b5a96",
            EventActor.System,
            Instant.FromUtc(2026, 11, 28, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.Connector.Should().Be(Connector.AzureDevOps);
        roundTripped.SystemId.Should().Be(original.SystemId);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void ExternalIdentityMappingMergedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — two statuses, a set and a null employee id, and the kept mapping it relates to.
        var original = new ExternalIdentityMappingMergedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ExternalIdentityMappingStatus.ManuallyMapped,
            Guid.NewGuid(),
            ExternalIdentityMappingStatus.Ignored,
            null,
            EventActor.System,
            Instant.FromUtc(2026, 11, 28, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.MergedIntoId.Should().Be(original.MergedIntoId);
        roundTripped.Status.Should().Be(ExternalIdentityMappingStatus.ManuallyMapped);
        roundTripped.EmployeeId.Should().Be(original.EmployeeId);
        roundTripped.KeptStatus.Should().Be(ExternalIdentityMappingStatus.Ignored);
        roundTripped.KeptEmployeeId.Should().BeNull();
        roundTripped.RelatedAggregates.Should().ContainSingle()
            .Which.Should().Be(new AggregateReference("ExternalIdentityMapping", original.MergedIntoId));
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    [Fact]
    public void EmployeeManagerChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange — two nullable ids, one of them null.
        var original = new EmployeeManagerChangedEvent(
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            EventActor.User("admin-1"),
            Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Id.Should().Be(original.Id);
        roundTripped.PreviousManagerId.Should().BeNull();
        roundTripped.ManagerId.Should().Be(original.ManagerId);
        roundTripped.Timestamp.Should().Be(original.Timestamp);
    }

    private static T RoundTrip<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, Options);
        return JsonSerializer.Deserialize<T>(json, Options)
            ?? throw new InvalidOperationException($"{typeof(T).Name} deserialized to null.");
    }

    /// <summary>Minimal <see cref="ISimpleProject"/> so the event can be constructed without the full aggregate.</summary>
    private sealed record SimpleProjectStub(Guid Id, ProjectKey Key, string Name, string Description) : ISimpleProject;

    /// <summary>Minimal <see cref="ISimpleProgram"/> so the event can be constructed without the full aggregate.</summary>
    private sealed record SimpleProgramStub(Guid Id, int Key, string Name, string Description) : ISimpleProgram;

    /// <summary>Minimal <see cref="ISimpleIteration"/> so the event can be constructed without the full aggregate.</summary>
    private sealed record SimpleIterationStub(
        Guid Id, int Key, string Name, IterationType Type, IterationDateRange DateRange, Guid? TeamId)
        : ISimpleIteration;

    /// <summary>Minimal <see cref="IStrategicThemeData"/> so the event can be constructed without the full aggregate.</summary>
    private sealed record StrategicThemeDataStub(Guid Id, int Key, string Name, string Description, StrategicThemeState State)
        : IStrategicThemeData;

    [Fact]
    public void IntakeRequestEstimateChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - a nested estimate record at one end and null at the other, and the closed-set source.
        var original = new IntakeRequestEstimateChangedEvent(
            Guid.NewGuid(), 12,
            new IntakeRequestEstimateDetails("L", Guid.NewGuid(), "T-Shirt Sizes", 2),
            null,
            IntakeRequestEstimateSource.Rerouted,
            EventActor.System,
            Instant.FromUtc(2026, 1, 2, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.From.Should().Be(original.From);
        roundTripped.To.Should().BeNull();
        roundTripped.Source.Should().Be(IntakeRequestEstimateSource.Rerouted);
        roundTripped.FromCard.Should().BeNull();
        roundTripped.ToCard.Should().BeNull();
        roundTripped.PokerRound.Should().BeNull();
    }

    [Fact]
    public void IntakeRequestEstimateChangedEvent_FromAPokerRound_RoundTripsItsCardsAndRound()
    {
        // Arrange - a card replaced by another card, published from a round.
        var round = new IntakeRequestEstimatePokerRound(Guid.NewGuid(), Guid.NewGuid());
        var original = new IntakeRequestEstimateChangedEvent(
            Guid.NewGuid(), 12, null, null,
            IntakeRequestEstimateSource.PokerRound,
            EventActor.System,
            Instant.FromUtc(2026, 1, 2, 12, 0, 0),
            fromCard: "?",
            toCard: "∞",
            pokerRound: round);

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.Source.Should().Be(IntakeRequestEstimateSource.PokerRound);
        roundTripped.FromCard.Should().Be("?");
        roundTripped.ToCard.Should().Be("∞");
        roundTripped.PokerRound.Should().Be(round);
        roundTripped.EventVersion.Should().Be("1.2");
    }

    [Fact]
    public void IntakeDeskEstimationScaleChangedEvent_RoundTripsThroughDurableSerializer()
    {
        // Arrange - a desk moving from no scale to a pinned version.
        var original = new IntakeDeskEstimationScaleChangedEvent(
            Guid.NewGuid(), 3, null, null, null, null, Guid.NewGuid(), "Fibonacci", Guid.NewGuid(), 4,
            ScaleChangeEstimateHandling.Clear, EventActor.System, Instant.FromUtc(2026, 1, 2, 12, 0, 0));

        // Act
        var roundTripped = RoundTrip(original);

        // Assert
        roundTripped.FromScaleId.Should().BeNull();
        roundTripped.FromScaleVersionNumber.Should().BeNull();
        roundTripped.ToScaleId.Should().Be(original.ToScaleId);
        roundTripped.ToScaleName.Should().Be("Fibonacci");
        roundTripped.ToScaleVersionId.Should().Be(original.ToScaleVersionId);
        roundTripped.ToScaleVersionNumber.Should().Be(4);
        roundTripped.OpenEstimates.Should().Be(ScaleChangeEstimateHandling.Clear);
    }

    [Fact]
    public void IntakeDeskEstimationScaleChangedEvent_PayloadWrittenBeforeOpenEstimates_StillDeserializes()
    {
        // Arrange — the 1.0 shape: no decision for open estimates
        var payload = """
            {
              "Id": "019f2a10-0000-7000-8000-000000000011",
              "Key": 3,
              "FromScaleId": null,
              "FromScaleName": null,
              "FromScaleVersionId": null,
              "FromScaleVersionNumber": null,
              "ToScaleId": "019f2a10-0000-7000-8000-000000000012",
              "ToScaleName": "Fibonacci",
              "ToScaleVersionId": "019f2a10-0000-7000-8000-000000000013",
              "ToScaleVersionNumber": 1,
              "Timestamp": "2026-03-01T12:00:00Z",
              "EventId": "019f2a10-0000-7000-8000-000000000014",
              "Actor": { "Kind": 1, "UserId": null, "EmployeeId": null },
              "EventVersion": "1.0"
            }
            """;

        // Act
        var restored = JsonSerializer.Deserialize<IntakeDeskEstimationScaleChangedEvent>(payload, Options);

        // Assert
        restored.Should().NotBeNull();
        restored!.ToScaleName.Should().Be("Fibonacci");
        restored.OpenEstimates.Should().BeNull();
        restored.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void BusinessOrganizationEvents_ShouldRoundTrip_WithTheirParentPeriods()
    {
        // Arrange
        var actor = EventActor.User("user-1", Guid.NewGuid());
        var now = Instant.FromUtc(2026, 6, 1, 9, 0);
        var (id, periodId, from, to) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (start, effectiveOn) = (new LocalDate(2026, 1, 1), new LocalDate(2026, 7, 1));
        BusinessOrganizationParentPeriodValues[] before = [new(periodId, from, new FlexibleDateRange(start))];
        BusinessOrganizationParentPeriodValues[] after = [new(periodId, from, new FlexibleDateRange(start, effectiveOn.PlusDays(-1))), new(Guid.NewGuid(), to, new FlexibleDateRange(effectiveOn))];
        RecordOwnerPeriodValues[] ownersBefore = [new(periodId, from, new FlexibleDateRange(start))];
        RecordOwnerPeriodValues[] ownersAfter = [new(periodId, to, new FlexibleDateRange(effectiveOn))];
        DomainEvent[] events =
        [
            new BusinessOrganizationCreatedEvent(id, 4, "Sales", new BusinessOrganizationCode("SALES"), "Sells", Guid.NewGuid(), from, start, actor, now),
            new BusinessOrganizationDetailsUpdatedEvent(id, 4, "Sales", new BusinessOrganizationCode("SALES"), null, null, new BusinessOrganizationDetailsValues("Selling", new BusinessOrganizationCode("SELL"), "Sells", Guid.NewGuid()), actor, now),
            new BusinessOrganizationMovedEvent(id, 4, from, to, effectiveOn, after, before, actor, now),
            new BusinessOrganizationParentPeriodCorrectedEvent(id, 4, periodId, from, to, start, effectiveOn, after, before, actor, now),
            new BusinessOrganizationMoveCanceledEvent(id, 4, to, from, effectiveOn, before, after, actor, now),
            new BusinessOrganizationEndedEvent(id, 4, from, effectiveOn, actor, now),
            new BusinessOrganizationEndCorrectedEvent(id, 4, from, effectiveOn, effectiveOn.PlusDays(9), actor, now),
            new BusinessOrganizationReinstatedEvent(id, 4, from, effectiveOn, actor, now),
            new BusinessOrganizationDeletedEvent(id, 4, "Sales", new BusinessOrganizationCode("SALES"), from, actor, now),
            new RecordOwnerChangedEvent(id, "test.crew", "Crew", Guid.NewGuid(), from, to, effectiveOn, ownersAfter, ownersBefore, actor, now),
            new RecordOwnerPeriodCorrectedEvent(id, "test.crew", "Crew", Guid.NewGuid(), periodId, from, to, start, effectiveOn, ownersAfter, ownersBefore, actor, now),
            new RecordOwnershipRemovedEvent(id, "test.crew", "Crew", Guid.NewGuid(), ownersBefore, actor, now),
        ];

        foreach (var original in events)
        {
            // Act
            var restored = JsonSerializer.Deserialize(JsonSerializer.Serialize(original, original.GetType(), Options), original.GetType(), Options);

            // Assert
            restored.Should().BeEquivalentTo(original, o => o.PreferringRuntimeMemberTypes());
        }
    }
}
