using AwesomeAssertions;
using NodaTime;
using NodaTime.Extensions;
using NodaTime.Testing;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.ProductManagement.Domain;
using Wayd.ProductManagement.Domain.Models;
using Wayd.ProductManagement.Domain.Tests.Data;
using Wayd.Tests.Shared;

// The delivery artifact record, not System.Version.
using Version = Wayd.ProductManagement.Domain.Models.Version;

namespace Wayd.ProductManagement.Domain.Tests.Sut.Models;

/// <summary>
/// Moving a record onto a different workflow. Statuses are never shared between workflows, so every
/// record in a scope has to be translated when its container is reassigned.
/// </summary>
public sealed class SwitchWorkflowTests
{
    private const string ProductName = "Checkout";

    private readonly TestingDateTimeProvider _dateTimeProvider;

    public SwitchWorkflowTests()
    {
        ProductWorkflowOwners.Register();
        _dateTimeProvider = new(new FakeClock(DateTime.UtcNow.ToInstant()));
    }

    private static StatusWorkflow VersionWorkflow(string name)
    {
        var workflow = StatusWorkflow.Create(name, null, ProductWorkflowOwners.Version.Key, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0)).Value;
        workflow.AddStatus("Planned", null, StatusCategory.Proposed, StatusWorkflow.NoAlias, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        workflow.AddStatus("Ready", null, StatusCategory.Active, (int)ProductStatusAlias.Ready, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        workflow.AddStatus("Released", null, StatusCategory.Done, (int)ProductStatusAlias.Released, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        workflow.AddStatus("Withdrawn", null, StatusCategory.Removed, (int)ProductStatusAlias.Withdrawn, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        return workflow;
    }

    private static StatusWorkflow ProductWorkflow(string name)
    {
        var at = Instant.FromUtc(2026, 1, 15, 9, 30, 0);
        var workflow = StatusWorkflow.Create(name, null, ProductWorkflowOwners.Product.Key, EventActor.System, at).Value;
        workflow.AddStatus("Concept", null, StatusCategory.Proposed, StatusWorkflow.NoAlias, EventActor.System, at);
        workflow.AddStatus("Active", null, StatusCategory.Active, (int)ProductStatusAlias.Active, EventActor.System, at);
        workflow.AddStatus("Retired", null, StatusCategory.Done, (int)ProductStatusAlias.Retired, EventActor.System, at);

        return workflow;
    }

    private Version VersionOn(StatusWorkflow workflow)
    {
        var planned = StatusRef.From(workflow.Statuses.Single(s => s.Name == "Planned"));

        return Version.Create(
            Guid.CreateVersion7(), "4.8.2", null, null, null, true, planned,
            ProductName, EventActor.System, _dateTimeProvider.Now).Value;
    }

    #region Moving a record

    [Fact]
    public void SwitchWorkflow_ShouldMoveTheRecordOntoTheMappedStatus()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        var replacement = VersionWorkflow("New");
        var sut = VersionOn(old);
        var remap = StatusRemap.AutoMap(old, replacement).Value;

        // Act
        var result = sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now, "Annual workflow change.");

        // Assert
        // Same name, different workflow — so a different status id.
        result.IsSuccess.Should().BeTrue();
        sut.StatusName.Should().Be("Planned");
        sut.StatusId.Should().Be(replacement.Statuses.Single(s => s.Name == "Planned").Id);
    }

    [Fact]
    public void SwitchWorkflow_ShouldRecordTheMoveAsATransition()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        var replacement = VersionWorkflow("New");
        var sut = VersionOn(old);
        var remap = StatusRemap.AutoMap(old, replacement).Value;

        // Act
        sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now, "Annual workflow change.");

        // Assert
        // A switch is visible in the history rather than a silent rewrite: the transition carries the
        // old workflow's status and the new one's.
        var transition = sut.StatusTransitions.Last();
        transition.WorkflowId.Should().Be(replacement.Id);
        transition.FromStatusId.Should().Be(old.Statuses.Single(s => s.Name == "Planned").Id);
        transition.ToStatusId.Should().Be(replacement.Statuses.Single(s => s.Name == "Planned").Id);
        transition.Reason.Should().Be("Annual workflow change.");
    }

    [Fact]
    public void SwitchWorkflow_ShouldRaiseTheSwitch_CarryingBothEnds()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        var replacement = VersionWorkflow("New");
        var sut = VersionOn(old);
        var remap = StatusRemap.AutoMap(old, replacement).Value;
        var oldPlanned = old.Statuses.Single(s => s.Name == "Planned");
        var newPlanned = replacement.Statuses.Single(s => s.Name == "Planned");

        // Act
        sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now, "Annual workflow change.");

        // Assert
        var raised = sut.DomainEvents.OfType<StatusWorkflowSwitchedEvent>().Should().ContainSingle().Subject;
        raised.EventId.Should().Be(sut.StatusTransitions.Last().Id);
        raised.OwnerType.Should().Be(ProductWorkflowOwners.Version.Key);
        raised.RecordId.Should().Be(sut.Id);
        raised.FromWorkflowId.Should().Be(old.Id);
        raised.FromStatusId.Should().Be(oldPlanned.Id);
        raised.FromCategory.Should().Be(StatusCategory.Proposed);
        raised.ToWorkflowId.Should().Be(replacement.Id);
        raised.ToStatusId.Should().Be(newPlanned.Id);
        raised.ToCategory.Should().Be(StatusCategory.Proposed);
        raised.Reason.Should().Be("Annual workflow change.");
        raised.Timestamp.Should().Be(_dateTimeProvider.Now);
    }

    [Fact]
    public void SwitchWorkflow_ShouldCarryTheAliases_WhenTheStatusHasOne()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        var replacement = VersionWorkflow("New");
        var sut = VersionOn(old);
        sut.Cut(Instant.FromUtc(2026, 9, 1, 12, 0),
            StatusRef.From(old.Statuses.Single(s => s.Name == "Ready")),
            ProductName, EventActor.System, _dateTimeProvider.Now);
        var remap = StatusRemap.AutoMap(old, replacement).Value;

        // Act
        sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = sut.DomainEvents.OfType<StatusWorkflowSwitchedEvent>().Should().ContainSingle().Subject;
        raised.FromAlias.Should().Be((int)ProductStatusAlias.Ready);
        raised.ToAlias.Should().Be((int)ProductStatusAlias.Ready);
    }

    [Fact]
    public void SwitchWorkflow_ShouldTranslateByAlias_WhenTheNewWorkflowRenamedTheStatus()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        var replacement = StatusWorkflow.Create("New", null, ProductWorkflowOwners.Version.Key, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0)).Value;
        replacement.AddStatus("Queued", null, StatusCategory.Proposed, StatusWorkflow.NoAlias, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        replacement.AddStatus("Cut", null, StatusCategory.Active, (int)ProductStatusAlias.Ready, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        replacement.AddStatus("Shipped", null, StatusCategory.Done, (int)ProductStatusAlias.Released, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        replacement.AddStatus("Pulled", null, StatusCategory.Removed, (int)ProductStatusAlias.Withdrawn, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        var sut = VersionOn(old);
        sut.Cut(Instant.FromUtc(2026, 9, 1, 12, 0),
            StatusRef.From(old.Statuses.Single(s => s.Name == "Ready")),
            ProductName, EventActor.System, _dateTimeProvider.Now);

        var remap = StatusRemap.AutoMap(old, replacement).Value;

        // Act
        var result = sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);

        // Assert
        // "Ready" became "Cut", but both mean Ready, so the record lands correctly without anyone
        // deciding anything.
        result.IsSuccess.Should().BeTrue();
        sut.StatusName.Should().Be("Cut");
    }

    [Fact]
    public void SwitchWorkflow_ShouldMoveTheRecord_WhateverMovesTheTargetWorkflowAllows()
    {
        // A migration must never be blocked by the target's transitions. The remap's targets carry
        // them, and no status on the old workflow is one any move is allowed from, so only the
        // exemption lets the record across.
        // Arrange
        var at = Instant.FromUtc(2026, 1, 15, 9, 30, 0);
        var old = ProductWorkflow("Old");
        var gated = ProductWorkflow("Gated");
        var concept = gated.Statuses.Single(s => s.Name == "Concept").Id;
        var active = gated.Statuses.Single(s => s.Name == "Active").Id;
        var retired = gated.Statuses.Single(s => s.Name == "Retired").Id;
        gated.SetTransitionMode(TransitionMode.Restricted, EventActor.System, at);
        gated.SetTransitions([new(concept, active), new(active, retired)], EventActor.System, at);

        var product = Product.Create(
            ProductName, null, Guid.CreateVersion7(), null, null,
            StatusRef.From(old.Statuses.Single(s => s.Name == "Active")), EventActor.System, _dateTimeProvider.Now);
        var remap = StatusRemap.AutoMap(old, gated).Value;
        remap.For(product.StatusId)!.AllowedFrom.Should().NotBeNull().And.NotContain(product.StatusId);

        // Act
        var result = product.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        product.StatusId.Should().Be(active);
        product.StatusWorkflowId.Should().Be(gated.Id);
    }

    [Fact]
    public void SwitchWorkflow_ShouldMoveTheRecord_WhateverConditionsTheTargetWorkflowsMovesCarry()
    {
        // A migration passes no reason, and must not be refused for that: every move into each target
        // status here needs one, and the switch still goes through.
        // Arrange
        var at = Instant.FromUtc(2026, 1, 15, 9, 30, 0);
        var old = ProductWorkflow("Old");
        var gated = ProductWorkflow("Gated");
        var concept = gated.Statuses.Single(s => s.Name == "Concept").Id;
        var active = gated.Statuses.Single(s => s.Name == "Active").Id;
        var retired = gated.Statuses.Single(s => s.Name == "Retired").Id;
        TransitionConditionKind[] reason = [TransitionConditionKind.RequiresReason];
        gated.SetTransitionMode(TransitionMode.Restricted, EventActor.System, at);
        gated.SetTransitions(
            [new(concept, active, reason), new(active, retired, reason), new(retired, concept, reason)], EventActor.System, at);

        var product = Product.Create(
            ProductName, null, Guid.CreateVersion7(), null, null,
            StatusRef.From(old.Statuses.Single(s => s.Name == "Active")), EventActor.System, _dateTimeProvider.Now);
        var remap = StatusRemap.AutoMap(old, gated).Value;
        remap.For(product.StatusId)!.ConditionsFrom.Should().NotBeEmpty("the remap's target carries the gated workflow's conditions");

        // Act
        var result = product.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        product.StatusId.Should().Be(active);
        product.StatusTransitions.Last().Reason.Should().BeNull();
    }

    #endregion Moving a record

    #region Refusals

    [Fact]
    public void SwitchWorkflow_ShouldFail_WhenTheRemapIsIncomplete()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        old.AddStatus("On Hold", null, StatusCategory.Active, StatusWorkflow.NoAlias, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        var replacement = VersionWorkflow("New");
        replacement.AddStatus("Paused", null, StatusCategory.Active, StatusWorkflow.NoAlias, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        replacement.AddStatus("Deferred", null, StatusCategory.Active, StatusWorkflow.NoAlias, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));

        var sut = VersionOn(old);
        var remap = StatusRemap.AutoMap(old, replacement).Value;

        // Act
        var result = sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);

        // Assert
        // The switch is validated, not repaired — a record is never left holding a status its workflow
        // does not contain.
        remap.IsComplete.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Every status must be mapped before records can be moved.");
        sut.DomainEvents.OfType<StatusWorkflowSwitchedEvent>().Should().BeEmpty();
    }

    [Fact]
    public void SwitchWorkflow_ShouldFail_ForARecordFromADifferentWorkflow()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        var replacement = VersionWorkflow("New");
        var unrelated = VersionWorkflow("Unrelated");

        var sut = VersionOn(unrelated);
        var remap = StatusRemap.AutoMap(old, replacement).Value;

        // Act
        var result = sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);

        // Assert
        // Guessing would strand it silently.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("This record's status is not in the workflow being moved from.");
        sut.DomainEvents.OfType<StatusWorkflowSwitchedEvent>().Should().BeEmpty();
    }

    #endregion Refusals

    #region Resumability

    [Fact]
    public void SwitchWorkflow_ShouldBeANoOp_ForARecordAlreadyMoved()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        var replacement = VersionWorkflow("New");
        var sut = VersionOn(old);
        var remap = StatusRemap.AutoMap(old, replacement).Value;

        sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);
        var afterFirst = sut.StatusTransitionCount;

        // Act
        var result = sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);

        // Assert
        // A large migration runs in batches and may be re-run after an interruption; re-running over a
        // record already moved must not record a second transition.
        result.IsSuccess.Should().BeTrue();
        sut.StatusTransitionCount.Should().Be(afterFirst);
    }

    [Fact]
    public void SwitchWorkflow_ShouldNotRaise_ForARecordAlreadyMoved()
    {
        // Arrange
        var old = VersionWorkflow("Old");
        var replacement = VersionWorkflow("New");
        var sut = VersionOn(old);
        var remap = StatusRemap.AutoMap(old, replacement).Value;

        sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);
        sut.ClearDomainEvents();

        // Act
        var result = sut.SwitchWorkflow(remap, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.DomainEvents.Should().BeEmpty();
    }

    #endregion Resumability
}
