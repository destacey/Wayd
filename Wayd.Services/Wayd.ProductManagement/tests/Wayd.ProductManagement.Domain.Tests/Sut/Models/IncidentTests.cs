using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ProductManagement.Incidents;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.ProductManagement.Domain.Models;
using Wayd.ProductManagement.Domain.Tests.Data;
using Wayd.Tests.Shared.Extensions;

namespace Wayd.ProductManagement.Domain.Tests.Sut.Models;

public sealed class IncidentTests
{
    private static readonly Instant Timestamp = Instant.FromUtc(2026, 4, 1, 12, 0, 0);

    [Fact]
    public void Create_ShouldOpenTheIncident()
    {
        // Arrange
        var commanderId = Guid.CreateVersion7();
        var submittedById = Guid.CreateVersion7();
        var reportedById = Guid.CreateVersion7();
        var severityLevelId = Guid.CreateVersion7();
        var productId = Guid.CreateVersion7();

        // Act
        var result = Incident.Create(
            "Checkout unavailable",
            "Payments failing in production.",
            "   ",
            commanderId,
            severityLevelId,
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [productId],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            submittedById,
            reportedById);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Title.Should().Be("Checkout unavailable");
        result.Value.Symptoms.Should().Be("Payments failing in production.");
        result.Value.RootCause.Should().BeNull();
        result.Value.ExecutePostPersistenceActions();
        var created = result.Value.DomainEvents.OfType<IncidentCreatedEvent>().Should().ContainSingle().Subject;
        created.Symptoms.Should().Be("Payments failing in production.");
        created.RootCause.Should().BeNull();
        created.Title.Should().Be("Checkout unavailable");
        created.ProductIds.Should().BeEquivalentTo([productId]);
        created.ReleaseIds.Should().BeEmpty();
        result.Value.CommanderEmployeeId.Should().Be(commanderId);
        result.Value.SubmittedByEmployeeId.Should().Be(submittedById);
        result.Value.ReportedByEmployeeId.Should().Be(reportedById);
        created.SubmittedByEmployeeId.Should().Be(submittedById);
        created.ReportedByEmployeeId.Should().Be(reportedById);
        created.CommanderEmployeeId.Should().Be(commanderId);
        result.Value.StatusAlias.Should().Be(ProductStatusAlias.Open);
        result.Value.ProductLinks.Should().ContainSingle().Which.ProductId.Should().Be(productId);
    }

    [Fact]
    public void Create_ShouldFail_WhenResponseStartsBeforeNotice()
    {
        // Act
        var result = Incident.Create(
            "Latency spike",
            null,
            null,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Timestamp,
            startedAt: Timestamp.Minus(Duration.FromMinutes(5)),
            recoveredAt: null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            Guid.CreateVersion7(),
            Guid.CreateVersion7());

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Create_ShouldOpenWithoutACommander()
    {
        // Arrange
        var submittedById = Guid.CreateVersion7();
        var reportedById = Guid.CreateVersion7();

        // Act
        var result = Incident.Create(
            "Checkout unavailable",
            null,
            null,
            commanderEmployeeId: null,
            Guid.CreateVersion7(),
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            submittedById,
            reportedById);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.CommanderEmployeeId.Should().BeNull();
        result.Value.SubmittedByEmployeeId.Should().Be(submittedById);
        result.Value.ReportedByEmployeeId.Should().Be(reportedById);
    }

    [Fact]
    public void Create_ShouldFail_WhenNobodyReportedIt()
    {
        // Act
        var result = Incident.Create(
            "Checkout unavailable",
            null,
            null,
            commanderEmployeeId: null,
            Guid.CreateVersion7(),
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            Guid.CreateVersion7(),
            Guid.Empty);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void UpdateDetails_ShouldChangeWhoReportedIt_AndLeaveWhoOpenedIt()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        var openedBy = incident.SubmittedByEmployeeId;
        var reportedBy = incident.ReportedByEmployeeId;
        var nextReportedBy = Guid.CreateVersion7();
        incident.ClearDomainEvents();

        // Act
        var result = incident.UpdateDetails(
            incident.Title,
            incident.Symptoms,
            incident.RootCause,
            incident.SeverityLevelId,
            incident.NoticedAt,
            incident.StartedAt,
            incident.RecoveredAt,
            [],
            EventActor.System,
            Timestamp,
            reportedByEmployeeId: nextReportedBy);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.ReportedByEmployeeId.Should().Be(nextReportedBy);
        incident.SubmittedByEmployeeId.Should().Be(openedBy);
        var changed = incident.DomainEvents.OfType<IncidentReportedByChangedEvent>().Should().ContainSingle().Subject;
        changed.FromReportedByEmployeeId.Should().Be(reportedBy);
        changed.ToReportedByEmployeeId.Should().Be(nextReportedBy);
    }

    [Fact]
    public void UpdateDetails_ShouldClearTheCommander()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        var commander = incident.CommanderEmployeeId;
        incident.ClearDomainEvents();

        // Act
        var result = incident.UpdateDetails(
            incident.Title,
            incident.Symptoms,
            incident.RootCause,
            incident.SeverityLevelId,
            incident.NoticedAt,
            incident.StartedAt,
            incident.RecoveredAt,
            [],
            EventActor.System,
            Timestamp,
            setCommander: true,
            commanderEmployeeId: null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.CommanderEmployeeId.Should().BeNull();
        var changed = incident.DomainEvents.OfType<IncidentCommanderChangedEvent>().Should().ContainSingle().Subject;
        changed.FromCommanderEmployeeId.Should().Be(commander);
        changed.ToCommanderEmployeeId.Should().BeNull();
    }

    [Fact]
    public void AddTimelineNote_ShouldAppendNote()
    {
        // Arrange
        var commanderId = Guid.CreateVersion7();
        var incident = Incident.Create(
            "Latency spike",
            null,
            null,
            commanderId,
            Guid.CreateVersion7(),
            Timestamp,
            null,
            null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            commanderId,
            commanderId).Value;

        // Act
        var result = incident.AddTimelineNote(
            "Checking card vault deploy.",
            commanderId,
            Timestamp.Plus(Duration.FromMinutes(4)),
            EventActor.System,
            Timestamp.Plus(Duration.FromMinutes(4)));

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.TimelineNotes.Should().ContainSingle().Which.Body.Should().Be("Checking card vault deploy.");
    }

    [Fact]
    public void RecordLinkTimelineEntry_ShouldRaiseIncidentTimelineLinkRecordedEvent()
    {
        // Arrange
        var commanderId = Guid.CreateVersion7();
        var incident = Incident.Create(
            "Latency spike",
            null,
            null,
            commanderId,
            Guid.CreateVersion7(),
            Timestamp,
            null,
            null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            commanderId,
            commanderId).Value;
        var actor = EventActor.User(Guid.CreateVersion7().ToString(), commanderId);

        // Act
        var result = incident.RecordLinkTimelineEntry(
            IncidentTimelineLinkKind.WorkItem,
            IncidentTimelineLinkAction.Added,
            "INC-42",
            fromLabel: null,
            toLabel: null,
            actor,
            Timestamp.Plus(Duration.FromMinutes(1)),
            Timestamp.Plus(Duration.FromMinutes(1)));

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentTimelineLinkRecordedEvent>();
    }

    [Fact]
    public void UpdateDetails_ShouldNotRaiseTimelineChanged_WhenTheRoundTripOnlyDropsSubMillisecondTicks()
    {
        // Arrange — 17:51:03.1234567, which a browser date sends back as 17:51:03.123.
        var noticed = Instant.FromUtc(2026, 4, 1, 17, 51, 3)
            + Duration.FromMilliseconds(123)
            + Duration.FromTicks(4567);
        var started = noticed + Duration.FromMinutes(5) + Duration.FromTicks(9);
        var incident = OpenIncident(noticed, started);
        var truncatedNoticed = Instant.FromUnixTimeMilliseconds(noticed.ToUnixTimeMilliseconds());
        var truncatedStarted = Instant.FromUnixTimeMilliseconds(started.ToUnixTimeMilliseconds());

        // Act
        var result = incident.UpdateDetails(
            "Checkout recovered",
            "Payments failing in production.",
            null,
            incident.SeverityLevelId,
            truncatedNoticed,
            truncatedStarted,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var details = incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentDetailsUpdatedEvent>().Subject;
        details.FromTitle.Should().Be("Checkout unavailable");
        details.ToTitle.Should().Be("Checkout recovered");
        details.FromSymptoms.Should().Be("Payments failing in production.");
        details.ToSymptoms.Should().Be("Payments failing in production.");
        details.FromRootCause.Should().BeNull();
        details.ToRootCause.Should().BeNull();
    }

    [Fact]
    public void UpdateDetails_ShouldRaiseTimelineChanged_WhenNoticedAtMoves()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);

        // Act
        var result = incident.UpdateDetails(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            incident.SeverityLevelId,
            Timestamp.Plus(Duration.FromMinutes(2)),
            startedAt: null,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentTimelineChangedEvent>();
    }

    [Fact]
    public void Create_ShouldLinkSeveralReleasesAndDeferTheChange()
    {
        // Arrange
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();

        // Act
        var incident = Incident.Create(
            "Checkout unavailable",
            null,
            null,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            [second, first, Guid.Empty]).Value;

        // Assert
        incident.ReleaseLinks.Select(link => link.ReleaseId).Should().BeEquivalentTo([first, second]);
        incident.DomainEvents.Should().BeEmpty();

        incident.ExecutePostPersistenceActions();

        incident.DomainEvents.OfType<IncidentReleasesChangedEvent>().Should().BeEmpty();
        var created = incident.DomainEvents.OfType<IncidentCreatedEvent>().Should().ContainSingle().Subject;
        created.ReleaseIds.Should().BeEquivalentTo([first, second]);
    }

    [Fact]
    public void UpdateDetails_ShouldRaiseReleaseChanges_WhenTheSetChanges()
    {
        // Arrange
        var kept = Guid.CreateVersion7();
        var removed = Guid.CreateVersion7();
        var added = Guid.CreateVersion7();
        var incident = OpenIncident(Timestamp, startedAt: null, [kept, removed]);

        // Act
        var result = incident.UpdateDetails(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            incident.SeverityLevelId,
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp,
            [kept, added]);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.ReleaseLinks.Select(link => link.ReleaseId).Should().BeEquivalentTo([kept, added]);
        var changed = incident.DomainEvents.OfType<IncidentReleasesChangedEvent>().Should().ContainSingle().Subject;
        changed.AddedReleaseIds.Should().BeEquivalentTo([added]);
        changed.RemovedReleaseIds.Should().BeEquivalentTo([removed]);
        changed.ReleaseIds.Should().BeEquivalentTo([kept, added]);
    }

    [Fact]
    public void UpdateDetails_ShouldNotRaiseReleaseChanges_WhenTheSetIsUnchanged()
    {
        // Arrange
        var releaseId = Guid.CreateVersion7();
        var incident = OpenIncident(Timestamp, startedAt: null, [releaseId]);

        // Act
        var result = incident.UpdateDetails(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            incident.SeverityLevelId,
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp,
            [releaseId, releaseId]);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.ReleaseLinks.Should().ContainSingle().Which.ReleaseId.Should().Be(releaseId);
        incident.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void UpdateDetails_ShouldRaiseDetailsChanged_WhenRootCauseIsRecorded()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);

        // Act
        var result = incident.UpdateDetails(
            "Checkout unavailable",
            "Payments failing in production.",
            "A bad deploy",
            incident.SeverityLevelId,
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.RootCause.Should().Be("A bad deploy");
        var details = incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentDetailsUpdatedEvent>().Subject;
        details.FromRootCause.Should().BeNull();
        details.ToRootCause.Should().Be("A bad deploy");
        details.FromSymptoms.Should().Be("Payments failing in production.");
        details.ToSymptoms.Should().Be("Payments failing in production.");
    }

    [Fact]
    public void Create_ShouldStoreRemediation()
    {
        // Arrange
        var submittedById = Guid.CreateVersion7();
        var reportedById = Guid.CreateVersion7();

        // Act
        var result = Incident.Create(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            commanderEmployeeId: null,
            Guid.CreateVersion7(),
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            submittedById,
            reportedById,
            remediation: "  Restored the checkout.  ");

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Remediation.Should().Be("Restored the checkout.");
        result.Value.ExecutePostPersistenceActions();
        var created = result.Value.DomainEvents.OfType<IncidentCreatedEvent>().Should().ContainSingle().Subject;
        created.Remediation.Should().Be("Restored the checkout.");
        created.EventVersion.Should().Be("1.1");
    }

    [Fact]
    public void Create_ShouldLeaveRemediationEmpty_WhenItIsBlank()
    {
        // Arrange
        var submittedById = Guid.CreateVersion7();
        var reportedById = Guid.CreateVersion7();

        // Act
        var result = Incident.Create(
            "Checkout unavailable",
            null,
            null,
            commanderEmployeeId: null,
            Guid.CreateVersion7(),
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            submittedById,
            reportedById,
            remediation: "   ");

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Remediation.Should().BeNull();
        result.Value.ExecutePostPersistenceActions();
        result.Value.DomainEvents.OfType<IncidentCreatedEvent>().Should().ContainSingle()
            .Which.Remediation.Should().BeNull();
    }

    [Fact]
    public void UpdateDetails_ShouldRaiseDetailsChanged_WhenRemediationIsRecorded()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);

        // Act
        var result = incident.UpdateDetails(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            incident.SeverityLevelId,
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp,
            remediation: "Rolled back the deploy");

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.Remediation.Should().Be("Rolled back the deploy");
        var details = incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentDetailsUpdatedEvent>().Subject;
        details.FromRemediation.Should().BeNull();
        details.ToRemediation.Should().Be("Rolled back the deploy");
        details.FromSymptoms.Should().Be("Payments failing in production.");
        details.ToSymptoms.Should().Be("Payments failing in production.");
        details.FromRootCause.Should().BeNull();
        details.ToRootCause.Should().BeNull();
        details.EventVersion.Should().Be("1.1");
    }

    [Fact]
    public void UpdateDetails_ShouldNotRaiseDetailsChanged_WhenRemediationIsUnchanged()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.UpdateDetails(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            incident.SeverityLevelId,
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp,
            remediation: "Rolled back the deploy");
        incident.ClearDomainEvents();

        // Act
        var result = incident.UpdateDetails(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            incident.SeverityLevelId,
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp,
            remediation: "  Rolled back the deploy  ");

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.Remediation.Should().Be("Rolled back the deploy");
        incident.DomainEvents.OfType<IncidentDetailsUpdatedEvent>().Should().BeEmpty();
    }

    [Fact]
    public void Create_ShouldRecordTheIncidentAsOpened_AfterALaterEdit()
    {
        // Arrange
        var productId = Guid.CreateVersion7();
        var releaseId = Guid.CreateVersion7();
        var incident = Incident.Create(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [productId],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            [releaseId]).Value;

        incident.UpdateDetails(
            "Renamed after open",
            "Different symptoms",
            "A bad deploy",
            Guid.CreateVersion7(),
            Timestamp.Plus(Duration.FromMinutes(2)),
            startedAt: null,
            recoveredAt: null,
            [],
            EventActor.System,
            Timestamp);

        // Act
        incident.ExecutePostPersistenceActions();

        // Assert
        var created = incident.DomainEvents.OfType<IncidentCreatedEvent>().Should().ContainSingle().Subject;
        created.Title.Should().Be("Checkout unavailable");
        created.Symptoms.Should().Be("Payments failing in production.");
        created.RootCause.Should().BeNull();
        created.ProductIds.Should().BeEquivalentTo([productId]);
        created.ReleaseIds.Should().BeEquivalentTo([releaseId]);
        incident.DomainEvents.OfType<IncidentReleasesChangedEvent>().Should().BeEmpty();
        incident.DomainEvents.OfType<IncidentProductsChangedEvent>().Should().ContainSingle()
            .Which.RemovedProductIds.Should().BeEquivalentTo([productId]);
    }

    [Fact]
    public void UpdateDetails_ShouldRaiseProductChanges_WhenTheSetChanges()
    {
        // Arrange
        var kept = Guid.CreateVersion7();
        var removed = Guid.CreateVersion7();
        var added = Guid.CreateVersion7();
        var incident = Incident.Create(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [kept, removed],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Value;

        // Act
        var result = incident.UpdateDetails(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            incident.SeverityLevelId,
            Timestamp,
            startedAt: null,
            recoveredAt: null,
            [kept, added],
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var changed = incident.DomainEvents.OfType<IncidentProductsChangedEvent>().Should().ContainSingle().Subject;
        changed.AddedProductIds.Should().BeEquivalentTo([added]);
        changed.RemovedProductIds.Should().BeEquivalentTo([removed]);
        changed.ProductIds.Should().BeEquivalentTo([kept, added]);
    }

    [Fact]
    public void BeginResponding_ShouldRecordTheStartOnTheStatusEvent()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        var started = Timestamp.Plus(Duration.FromMinutes(3));

        // Act
        var result = incident.BeginResponding(
            StatusRefFactory.For(StatusCategory.Active, ProductStatusAlias.Responding),
            EventActor.System,
            Timestamp,
            started);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.StartedAt.Should().Be(started);
        incident.StatusAlias.Should().Be(ProductStatusAlias.Responding);
        var changed = incident.DomainEvents.OfType<IncidentStatusChangedEvent>().Should().ContainSingle().Subject;
        changed.FromStartedAt.Should().BeNull();
        changed.ToStartedAt.Should().Be(started);
        incident.DomainEvents.OfType<IncidentTimelineChangedEvent>().Should().BeEmpty();
    }

    [Fact]
    public void BeginResponding_ShouldFail_WhenResponseStartsBeforeNotice()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);

        // Act
        var result = incident.BeginResponding(
            StatusRefFactory.For(StatusCategory.Active, ProductStatusAlias.Responding),
            EventActor.System,
            Timestamp,
            Timestamp.Minus(Duration.FromMinutes(5)));

        // Assert
        result.IsFailure.Should().BeTrue();
        incident.StatusAlias.Should().Be(ProductStatusAlias.Open);
        incident.StartedAt.Should().BeNull();
        incident.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void MarkRecovered_ShouldRecordRecoveryOnTheStatusEvent()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, Timestamp);
        var recovered = Timestamp.Plus(Duration.FromMinutes(10));

        // Act
        var result = incident.MarkRecovered(
            StatusRefFactory.For(StatusCategory.Active, ProductStatusAlias.Resolved),
            EventActor.System,
            recovered,
            recovered);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.RecoveredAt.Should().Be(recovered);
        var changed = incident.DomainEvents.OfType<IncidentStatusChangedEvent>().Should().ContainSingle().Subject;
        changed.ToAlias.Should().Be(ProductStatusAlias.Resolved);
        changed.FromRecoveredAt.Should().BeNull();
        changed.ToRecoveredAt.Should().Be(recovered);
    }

    [Fact]
    public void MarkRecovered_ShouldFail_WhenRecoveryIsBeforeResponse()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, Timestamp.Plus(Duration.FromMinutes(10)));

        // Act
        var result = incident.MarkRecovered(
            StatusRefFactory.For(StatusCategory.Active, ProductStatusAlias.Resolved),
            EventActor.System,
            Timestamp,
            Timestamp.Plus(Duration.FromMinutes(5)));

        // Assert
        result.IsFailure.Should().BeTrue();
        incident.StatusAlias.Should().Be(ProductStatusAlias.Open);
        incident.RecoveredAt.Should().BeNull();
    }

    [Fact]
    public void Close_ShouldMoveToClosed()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);

        // Act
        var result = incident.Close(
            StatusRefFactory.For(StatusCategory.Done, ProductStatusAlias.Closed),
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.StatusAlias.Should().Be(ProductStatusAlias.Closed);
        incident.DomainEvents.OfType<IncidentStatusChangedEvent>().Should().ContainSingle()
            .Which.ToAlias.Should().Be(ProductStatusAlias.Closed);
    }

    [Fact]
    public void Cancel_ShouldMoveToCanceled()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);

        // Act
        var result = incident.Cancel(
            StatusRefFactory.For(StatusCategory.Removed, ProductStatusAlias.Canceled),
            EventActor.System,
            Timestamp,
            " Duplicate ");

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.StatusAlias.Should().Be(ProductStatusAlias.Canceled);
        var changed = incident.DomainEvents.OfType<IncidentStatusChangedEvent>().Should().ContainSingle().Subject;
        changed.Reason.Should().Be("Duplicate");
        changed.Reason.Should().Be(incident.StatusTransitions.Last().Reason, "the activity and the status history say the same");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Cancel_ShouldRecordNoReason_WhenNoneIsGiven(string? reason)
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);

        // Act
        var result = incident.Cancel(
            StatusRefFactory.For(StatusCategory.Removed, ProductStatusAlias.Canceled),
            EventActor.System,
            Timestamp,
            reason);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.DomainEvents.OfType<IncidentStatusChangedEvent>().Should().ContainSingle()
            .Which.Reason.Should().BeNull();
    }

    [Fact]
    public void StatusMoves_BeforePersistence_AreRaisedAfterTheCreationWithTheKey()
    {
        // Arrange
        var incident = NewIncident(Timestamp, startedAt: null);
        var started = Timestamp.Plus(Duration.FromMinutes(3));
        var recovered = Timestamp.Plus(Duration.FromMinutes(10));

        // Act
        incident.BeginResponding(
            StatusRefFactory.For(StatusCategory.Active, ProductStatusAlias.Responding), EventActor.System, Timestamp, started)
            .IsSuccess.Should().BeTrue();
        incident.MarkRecovered(
            StatusRefFactory.For(StatusCategory.Active, ProductStatusAlias.Resolved), EventActor.System, Timestamp, recovered)
            .IsSuccess.Should().BeTrue();
        incident.Close(
            StatusRefFactory.For(StatusCategory.Done, ProductStatusAlias.Closed), EventActor.System, Timestamp)
            .IsSuccess.Should().BeTrue();

        var raisedBeforeSave = incident.DomainEvents.Count;
        incident.SetPrivate(i => i.Key, 731);
        incident.ExecutePostPersistenceActions();

        // Assert
        raisedBeforeSave.Should().Be(0);
        incident.DomainEvents.First().Should().BeOfType<IncidentCreatedEvent>().Which.Key.Should().Be(731);
        var moves = incident.DomainEvents.Skip(1).Cast<IncidentStatusChangedEvent>().ToList();
        moves.Select(m => m.ToAlias).Should().Equal(
            ProductStatusAlias.Responding, ProductStatusAlias.Resolved, ProductStatusAlias.Closed);
        moves.Should().OnlyContain(m => m.Key == 731);
        moves[0].ToStartedAt.Should().Be(started);
        moves[0].ToRecoveredAt.Should().BeNull("a move carries the dates it set, not those of a later one");
        moves[1].ToRecoveredAt.Should().Be(recovered);
    }

    [Fact]
    public void DateChange_BeforePersistence_KeepsItsOwnDates_WhenALaterEditMovesThem()
    {
        // Arrange — recovery recorded without leaving the status changes only the dates
        var incident = NewIncident(Timestamp, startedAt: null);
        var responding = StatusRefFactory.For(StatusCategory.Active, ProductStatusAlias.Responding);
        var started = Timestamp.Plus(Duration.FromMinutes(3));
        var recovered = Timestamp.Plus(Duration.FromMinutes(10));

        // Act
        incident.BeginResponding(responding, EventActor.System, Timestamp, started);
        incident.MarkRecovered(responding, EventActor.System, Timestamp, recovered);
        incident.UpdateDetails(
            incident.Title,
            incident.Symptoms,
            incident.RootCause,
            incident.SeverityLevelId,
            Timestamp.Plus(Duration.FromMinutes(1)),
            started.Plus(Duration.FromMinutes(1)),
            recovered.Plus(Duration.FromMinutes(1)),
            [],
            EventActor.System,
            Timestamp).IsSuccess.Should().BeTrue();
        incident.ClearDomainEvents();
        incident.SetPrivate(i => i.Key, 731);
        incident.ExecutePostPersistenceActions();

        // Assert
        incident.DomainEvents.OfType<IncidentStatusChangedEvent>().Should().ContainSingle()
            .Which.ToStartedAt.Should().Be(started);
        var timeline = incident.DomainEvents.OfType<IncidentTimelineChangedEvent>().Should().ContainSingle().Subject;
        timeline.Key.Should().Be(731);
        timeline.PreviousNoticedAt.Should().Be(Timestamp);
        timeline.NoticedAt.Should().Be(Timestamp);
        timeline.PreviousStartedAt.Should().Be(started);
        timeline.StartedAt.Should().Be(started);
        timeline.PreviousRecoveredAt.Should().BeNull();
        timeline.RecoveredAt.Should().Be(recovered);
    }

    [Fact]
    public void RecordLinkTimelineEntry_ShouldKeepTheTarget()
    {
        // Arrange
        var commanderId = Guid.CreateVersion7();
        var workItemId = Guid.CreateVersion7();
        var incident = OpenIncident(Timestamp, startedAt: null);
        var actor = EventActor.User(Guid.CreateVersion7().ToString(), commanderId);

        // Act
        var result = incident.RecordLinkTimelineEntry(
            IncidentTimelineLinkKind.WorkItem,
            IncidentTimelineLinkAction.Added,
            "INC-42",
            fromLabel: null,
            toLabel: null,
            actor,
            Timestamp,
            Timestamp,
            workItemId);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.TargetId.Should().Be(workItemId);
        incident.DomainEvents.OfType<IncidentTimelineLinkRecordedEvent>().Should().ContainSingle()
            .Which.TargetId.Should().Be(workItemId);
    }

    [Fact]
    public void LinkTeamsChat_ShouldStoreAPastedLink_AndNotTreatItAsCreatedByWayd()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.ClearDomainEvents();

        // Act
        var result = incident.LinkTeamsChat(
            "  https://teams.microsoft.com/l/chat/19%3Aabc/0  ",
            "  Bridge  ",
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.TeamsChat.Should().NotBeNull();
        incident.TeamsChat!.Connector.Should().Be(Connector.Teams);
        incident.TeamsChat.ExternalId.Should().BeNull();
        incident.TeamsChat.Title.Should().Be("Bridge");
        incident.TeamsChat.Link.Should().Be("https://teams.microsoft.com/l/chat/19%3Aabc/0");
        incident.TeamsChat.CreatedByWayd.Should().BeFalse();
        var linked = incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentTeamsChatLinkedEvent>().Subject;
        linked.FromTeamsChatLink.Should().BeNull();
        linked.ToTeamsChatLink.Should().Be(incident.TeamsChat.Link);
        linked.FromTeamsChatTitle.Should().BeNull();
        linked.ToTeamsChatTitle.Should().Be("Bridge");
        linked.FromTeamsChatCreatedByWayd.Should().BeFalse();
        linked.ToTeamsChatCreatedByWayd.Should().BeFalse();
        linked.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void LinkTeamsChat_ShouldNotRaise_WhenTheSameLinkIsStoredAgain()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.LinkTeamsChat("https://teams.microsoft.com/l/chat/19%3Aabc/0", "Bridge", EventActor.System, Timestamp);
        incident.ClearDomainEvents();

        // Act
        var result = incident.LinkTeamsChat(
            "https://teams.microsoft.com/l/chat/19%3Aabc/0",
            "  Bridge  ",
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void LinkTeamsChat_ShouldClearTheStoredChat_WhenTheLinkIsEmpty()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.LinkTeamsChat("https://teams.microsoft.com/l/chat/19%3Aabc/0", "Bridge", EventActor.System, Timestamp);
        incident.ClearDomainEvents();

        // Act
        var result = incident.LinkTeamsChat("  ", "ignored", EventActor.System, Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.TeamsChat.Should().BeNull();
        var linked = incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentTeamsChatLinkedEvent>().Subject;
        linked.FromTeamsChatLink.Should().Be("https://teams.microsoft.com/l/chat/19%3Aabc/0");
        linked.FromTeamsChatTitle.Should().Be("Bridge");
        linked.ToTeamsChatLink.Should().BeNull();
        linked.ToTeamsChatTitle.Should().BeNull();
        linked.ToTeamsChatCreatedByWayd.Should().BeFalse();
    }

    [Fact]
    public void LinkTeamsChat_ShouldNotRaise_WhenClearingAChatThatIsAlreadyEmpty()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.ClearDomainEvents();

        // Act
        var result = incident.LinkTeamsChat(null, "Bridge", EventActor.System, Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.TeamsChat.Should().BeNull();
        incident.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void LinkTeamsChat_ShouldRejectALinkThatIsNotHttps()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.ClearDomainEvents();

        // Act
        var result = incident.LinkTeamsChat("http://teams.microsoft.com/l/chat/1", null, EventActor.System, Timestamp);

        // Assert
        result.IsFailure.Should().BeTrue();
        incident.TeamsChat.Should().BeNull();
        incident.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RecordCreatedTeamsChat_ShouldStoreTheChatWaydCreated()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.ClearDomainEvents();

        // Act
        var result = incident.RecordCreatedTeamsChat(
            " 19:abc@thread.v2 ",
            " INC-12 Checkout ",
            " https://teams.microsoft.com/l/chat/19%3Aabc/0 ",
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.TeamsChat!.ExternalId.Should().Be("19:abc@thread.v2");
        incident.TeamsChat.Title.Should().Be("INC-12 Checkout");
        incident.TeamsChat.Link.Should().Be("https://teams.microsoft.com/l/chat/19%3Aabc/0");
        incident.TeamsChat.CreatedByWayd.Should().BeTrue();
        incident.TeamsChat.Connector.Should().Be(Connector.Teams);
        var created = incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentTeamsChatCreatedEvent>().Subject;
        created.FromTeamsChatId.Should().BeNull();
        created.FromTeamsChatLink.Should().BeNull();
        created.ToTeamsChatId.Should().Be("19:abc@thread.v2");
        created.ToTeamsChatTitle.Should().Be("INC-12 Checkout");
        created.ToTeamsChatLink.Should().Be(incident.TeamsChat.Link);
        created.ToTeamsChatCreatedByWayd.Should().BeTrue();
        created.EventVersion.Should().Be("1.0");
    }

    [Fact]
    public void RecordCreatedTeamsChat_ShouldNotReplaceAChatThatIsAlreadyStored()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.RecordCreatedTeamsChat(
            "19:first",
            "INC-1 First",
            "https://teams.microsoft.com/l/chat/first/0",
            EventActor.System,
            Timestamp);
        incident.ClearDomainEvents();

        // Act
        var result = incident.RecordCreatedTeamsChat(
            "19:second",
            "INC-1 Second",
            "https://teams.microsoft.com/l/chat/second/0",
            EventActor.System,
            Timestamp);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("This incident already has a Teams chat.");
        incident.TeamsChat!.ExternalId.Should().Be("19:first");
        incident.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void LinkTeamsChat_ShouldReplaceAChatWaydCreated()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.RecordCreatedTeamsChat(
            "19:first",
            "INC-1 First",
            "https://teams.microsoft.com/l/chat/first/0",
            EventActor.System,
            Timestamp);
        incident.ClearDomainEvents();

        // Act
        var result = incident.LinkTeamsChat(
            "https://teams.microsoft.com/l/chat/pasted/0",
            "Bridge",
            EventActor.System,
            Timestamp);

        // Assert
        result.IsSuccess.Should().BeTrue();
        incident.TeamsChat!.ExternalId.Should().BeNull();
        incident.TeamsChat.CreatedByWayd.Should().BeFalse();
        incident.TeamsChat.Link.Should().Be("https://teams.microsoft.com/l/chat/pasted/0");
        var linked = incident.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IncidentTeamsChatLinkedEvent>().Subject;
        linked.FromTeamsChatCreatedByWayd.Should().BeTrue();
        linked.ToTeamsChatCreatedByWayd.Should().BeFalse();
    }

    [Fact]
    public void RecordCreatedTeamsChat_ShouldRejectALinkThatIsNotHttps()
    {
        // Arrange
        var incident = OpenIncident(Timestamp, startedAt: null);
        incident.ClearDomainEvents();

        // Act
        var result = incident.RecordCreatedTeamsChat(
            "19:abc",
            "INC-1 Outage",
            "http://teams.microsoft.com/l/chat/1",
            EventActor.System,
            Timestamp);

        // Assert
        result.IsFailure.Should().BeTrue();
        incident.TeamsChat.Should().BeNull();
        incident.DomainEvents.Should().BeEmpty();
    }

    /// <summary>An open incident with a key, as a saved one has, so its status events are raised at once.</summary>
    private static Incident OpenIncident(Instant noticedAt, Instant? startedAt, IReadOnlyCollection<Guid>? releaseIds = null)
    {
        var incident = NewIncident(noticedAt, startedAt, releaseIds);
        incident.SetPrivate(i => i.Key, 1);
        return incident;
    }

    /// <summary>An open incident not yet saved, so it has no key.</summary>
    private static Incident NewIncident(Instant noticedAt, Instant? startedAt, IReadOnlyCollection<Guid>? releaseIds = null) =>
        Incident.Create(
            "Checkout unavailable",
            "Payments failing in production.",
            null,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            noticedAt,
            startedAt,
            recoveredAt: null,
            [],
            StatusRefFactory.Open(),
            EventActor.System,
            Timestamp,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            releaseIds).Value;
}
