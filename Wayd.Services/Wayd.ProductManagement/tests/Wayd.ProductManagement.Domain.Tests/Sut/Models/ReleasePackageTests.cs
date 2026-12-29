using AwesomeAssertions;
using NodaTime;
using NodaTime.Extensions;
using NodaTime.Testing;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ProductManagement;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.ProductManagement.Domain.Models;
using Wayd.ProductManagement.Domain.Tests.Data;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Extensions;

namespace Wayd.ProductManagement.Domain.Tests.Sut.Models;

public sealed class ReleasePackageTests
{
    private readonly TestingDateTimeProvider _dateTimeProvider;
    private readonly ReleasePackageFaker _faker;

    public ReleasePackageTests()
    {
        _dateTimeProvider = new(new FakeClock(DateTime.UtcNow.ToInstant()));
        _faker = new ReleasePackageFaker();
    }

    private static List<(Guid ProductId, Guid? ReleaseId, string Version, ManifestEntryKind Kind)> Manifest(int changed, int carriedForward)
    {
        var components = new List<(Guid, Guid?, string, ManifestEntryKind)>();

        for (var i = 0; i < changed; i++)
        {
            components.Add((Guid.CreateVersion7(), Guid.CreateVersion7(), $"1.{i}.0", ManifestEntryKind.Changed));
        }

        for (var i = 0; i < carriedForward; i++)
        {
            components.Add((Guid.CreateVersion7(), null, $"0.9.{i}", ManifestEntryKind.CarriedForward));
        }

        return components;
    }

    #region Create

    [Fact]
    public void Create_ShouldRecordChangedAndCarriedForwardComponentsAlike()
    {
        // Arrange
        var components = Manifest(changed: 4, carriedForward: 11);

        // Act
        var result = ReleasePackage.Create("2026.35", "Week 35", null, components, StatusRefFactory.For(StatusCategory.Proposed), EventActor.System, _dateTimeProvider.Now);

        // Assert
        // A weekly package where four of fifteen services changed still has to state what the other
        // eleven were running, or "what was in production on this date" is unanswerable.
        result.IsSuccess.Should().BeTrue();
        result.Value.Components.Should().HaveCount(15);
        result.Value.ChangedComponents.Should().HaveCount(4);
    }

    [Fact]
    public void Create_ShouldFail_WhenAComponentAppearsTwice()
    {
        // Arrange
        var productId = Guid.CreateVersion7();
        var components = new List<(Guid, Guid?, string, ManifestEntryKind)>
        {
            (productId, null, "1.0.0", ManifestEntryKind.Changed),
            (productId, null, "1.0.1", ManifestEntryKind.Changed)
        };

        // Act
        var result = ReleasePackage.Create("2026.35", null, null, components, StatusRefFactory.For(StatusCategory.Proposed), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A component can appear only once in a package manifest.");
    }

    [Fact]
    public void Create_ShouldFail_WhenNoComponentsAreSupplied()
    {
        // Act
        var result = ReleasePackage.Create("2026.35", null, null, [], StatusRefFactory.For(StatusCategory.Proposed), EventActor.System, _dateTimeProvider.Now);

        // Assert
        // A package with nothing in it records nothing; permitting one also makes "has this been
        // assembled yet" impossible to answer from the manifest.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A package must be assembled from at least one component.");
    }

    [Fact]
    public void Create_ShouldRaisePackageAssembledEvent_AfterPersistence()
    {
        // Arrange
        var components = Manifest(changed: 2, carriedForward: 3);

        // Act
        var sut = ReleasePackage.Create("2026.35", null, null, components, StatusRefFactory.For(StatusCategory.Proposed), EventActor.System, _dateTimeProvider.Now).Value;

        // Assert
        sut.DomainEvents.Should().BeEmpty();
        sut.PostPersistenceActions.First()();

        var assembled = sut.DomainEvents.OfType<PackageAssembledEvent>().Single();
        assembled.ComponentCount.Should().Be(5);
        assembled.ChangedCount.Should().Be(2);
    }

    [Fact]
    public void Create_ThenReleasedBeforeTheFirstSave_RecordsThePackageAsAssembled()
    {
        // Arrange — what the package import does: assemble the package, then release it from the same
        // row, all before one save
        var proposed = StatusRefFactory.For(StatusCategory.Proposed);
        var sut = ReleasePackage.Create("2026.35", null, null, Manifest(changed: 2, carriedForward: 3), proposed, EventActor.System, _dateTimeProvider.Now).Value;

        // Act
        sut.MarkReleased(Instant.FromUtc(2026, 9, 1, 2, 30), StatusRefFactory.Released(), EventActor.System, _dateTimeProvider.Now);
        sut.ExecutePostPersistenceActions();

        // Assert
        var assembled = sut.DomainEvents.OfType<PackageAssembledEvent>().Should().ContainSingle().Subject;
        assembled.StatusId.Should().Be(proposed.StatusId, "the release is its own event");
        assembled.StatusCategory.Should().Be(StatusCategory.Proposed);
        assembled.ComponentCount.Should().Be(5);
        assembled.ChangedCount.Should().Be(2);
    }

    [Fact]
    public void MarkReleased_BeforeTheFirstSave_IsRaisedAfterTheAssemblyWithTheKeyTheSaveAssigns()
    {
        // Arrange
        var released = StatusRefFactory.Released();
        var sut = ReleasePackage.Create("2026.35", null, null, Manifest(changed: 2, carriedForward: 3), StatusRefFactory.For(StatusCategory.Proposed), EventActor.System, _dateTimeProvider.Now).Value;

        // Act
        sut.MarkReleased(Instant.FromUtc(2026, 9, 1, 2, 30), released, EventActor.System, _dateTimeProvider.Now);
        var raisedBeforeSave = sut.DomainEvents.Count;
        sut.SetPrivate(p => p.Key, 731);
        sut.ExecutePostPersistenceActions();

        // Assert
        raisedBeforeSave.Should().Be(0);
        var events = sut.DomainEvents.ToList();
        events.Should().HaveCount(2);
        events[0].Should().BeOfType<PackageAssembledEvent>().Which.Key.Should().Be(731);
        events[1].Should().BeOfType<PackageReleasedEventV2>().Which.Should().BeEquivalentTo(
            new { Key = 731, Version = "2026.35", ComponentCount = 5, released.StatusId });
    }

    #endregion Create

    #region SetManifest

    [Fact]
    public void SetManifest_ShouldRaiseAmendedEvent_WhenReplacingAnExistingManifest()
    {
        // Arrange
        var existing = Manifest(changed: 1, carriedForward: 1)
            .Select(c => new ReleasePackageComponent(Guid.CreateVersion7(), c.ProductId, c.ReleaseId, c.Version, c.Kind));
        var sut = _faker.WithComponents(existing).Generate();

        // Act
        var result = sut.SetManifest(Manifest(changed: 3, carriedForward: 2), [], EventActor.System, _dateTimeProvider.Now);

        // Assert
        // Amending after assembly means an earlier answer to "what was running" was wrong, which is a
        // different fact from the package changing state.
        result.IsSuccess.Should().BeTrue();
        sut.Components.Should().HaveCount(5);
        sut.DomainEvents.Should().ContainSingle(e => e is PackageManifestAmendedEvent);
    }

    [Fact]
    public void SetManifest_WithAnIdenticalManifest_ShouldNotRaiseAnAmendedEvent()
    {
        // Arrange
        var components = Manifest(changed: 2, carriedForward: 3);
        var existing = components.Select(c => new ReleasePackageComponent(Guid.CreateVersion7(), c.ProductId, c.ReleaseId, c.Version, c.Kind));
        var sut = _faker.WithComponents(existing).Generate();

        // Act
        var result = sut.SetManifest(components, [], EventActor.System, _dateTimeProvider.Now);

        // Assert
        // Claiming an amendment when the record of what shipped is unchanged reports the one thing this
        // event exists to say, falsely.
        result.IsSuccess.Should().BeTrue();
        sut.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void SetManifest_ShouldRaiseAmendedEvent_WhenOnlyAComponentVersionChanges()
    {
        // Arrange
        var components = Manifest(changed: 2, carriedForward: 1);
        var existing = components.Select(c => new ReleasePackageComponent(Guid.CreateVersion7(), c.ProductId, c.ReleaseId, c.Version, c.Kind));
        var sut = _faker.WithComponents(existing).Generate();

        var amended = components.ToList();
        amended[0] = (amended[0].ProductId, amended[0].ReleaseId, "9.9.9", amended[0].Kind);

        // Act
        var result = sut.SetManifest(amended, [], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.DomainEvents.Should().ContainSingle(e => e is PackageManifestAmendedEvent);
    }

    [Fact]
    public void SetManifest_ShouldFail_WhenTheReplacementIsEmpty()
    {
        // Arrange
        var existing = Manifest(changed: 1, carriedForward: 1)
            .Select(c => new ReleasePackageComponent(Guid.CreateVersion7(), c.ProductId, c.ReleaseId, c.Version, c.Kind));
        var sut = _faker.WithComponents(existing).Generate();

        // Act
        var result = sut.SetManifest([], [], EventActor.System, _dateTimeProvider.Now);

        // Assert
        // Emptying a manifest would destroy the record that answers "what was running on this date"
        // while leaving the package otherwise intact.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A package manifest cannot be empty.");
        sut.Components.Should().HaveCount(2);
    }

    [Fact]
    public void SetManifest_ShouldFail_WhenThePackageIsWithdrawn()
    {
        // Arrange
        var sut = _faker.AsWithdrawn().Generate();

        // Act
        var result = sut.SetManifest(Manifest(changed: 1, carriedForward: 0), [], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A withdrawn package's manifest cannot be amended.");
    }

    [Fact]
    public void SetManifest_ShouldFail_WhenThePackageHasShipped()
    {
        // Once shipped the manifest is the record of what went out. Rewriting it would claim a set of
        // versions that never shipped together.
        // Arrange
        var components = Manifest(changed: 2, carriedForward: 1)
            .Select(c => new ReleasePackageComponent(Guid.CreateVersion7(), c.ProductId, c.ReleaseId, c.Version, c.Kind));
        var sut = _faker.WithComponents(components).Generate();
        sut.MarkReleased(Instant.FromUtc(2026, 8, 29, 2, 30), StatusRefFactory.Released(), EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = sut.SetManifest(Manifest(changed: 1, carriedForward: 0), [], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A released package's manifest cannot be amended.");
    }

    [Fact]
    public void SetManifest_ShouldFail_WhenAListingReleaseCarriesAManifestVersionDirectly()
    {
        // A release listing this package that also carries the version directly would announce the same
        // shipment twice.
        // Arrange
        var existing = Manifest(changed: 1, carriedForward: 1)
            .Select(c => new ReleasePackageComponent(Guid.CreateVersion7(), c.ProductId, c.ReleaseId, c.Version, c.Kind));
        var sut = _faker.WithComponents(existing).Generate();
        var versionId = Guid.CreateVersion7();
        (Guid, Guid?, string, ManifestEntryKind)[] amended = [(Guid.CreateVersion7(), versionId, "3.0.0", ManifestEntryKind.Changed)];

        // Act
        var result = sut.SetManifest(amended, [versionId], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("cannot also ship inside the package");
        sut.Components.Should().HaveCount(2);
        sut.DomainEvents.Should().BeEmpty();
    }

    #endregion SetManifest

    #region MarkReleased

    [Fact]
    public void MarkReleased_ShouldRecordTheShipMoment()
    {
        // Arrange
        var components = Manifest(changed: 2, carriedForward: 1)
            .Select(c => new ReleasePackageComponent(Guid.CreateVersion7(), c.ProductId, c.ReleaseId, c.Version, c.Kind));
        var sut = _faker.WithComponents(components).Generate();
        var releasedAt = Instant.FromUtc(2026, 8, 29, 2, 30);

        // Act
        var result = sut.MarkReleased(releasedAt, StatusRefFactory.Released(), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.ReleasedAt.Should().Be(releasedAt);
        sut.DomainEvents.OfType<PackageReleasedEventV2>().Should().ContainSingle()
            .Which.ReleasedAt.Should().Be(releasedAt);
    }

    [Fact]
    public void MarkReleased_ShouldFail_WhenTheManifestIsEmpty()
    {
        // Arrange
        // Create and SetManifest both refuse an empty manifest, so this state is only reachable through
        // the faker. The guard stays as a backstop for rows loaded from the database.
        var sut = _faker.Generate();

        // Act
        var result = sut.MarkReleased(Instant.FromUtc(2026, 8, 29, 2, 30), StatusRefFactory.Released(), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A package cannot be released with an empty manifest.");
    }

    #endregion MarkReleased

    #region CorrectDates

    [Fact]
    public void CorrectDates_ShouldChangeDatesWithoutMovingStatus()
    {
        // Arrange
        var sut = _faker
            .WithReleasedAt(Instant.FromUtc(2026, 9, 18, 2, 30))
            .WithStatusCategory(StatusCategory.Done)
            .Generate();
        var statusBefore = sut.StatusId;

        // Act
        var result = sut.CorrectDates(
            new LocalDate(2026, 9, 15), Instant.FromUtc(2026, 9, 17, 2, 30), EventActor.System, _dateTimeProvider.Now);

        // Assert
        // A correction says what was written down was wrong, not that the package moved.
        result.IsSuccess.Should().BeTrue();
        sut.TargetDate.Should().Be(new LocalDate(2026, 9, 15));
        sut.ReleasedAt.Should().Be(Instant.FromUtc(2026, 9, 17, 2, 30));
        sut.StatusId.Should().Be(statusBefore);
        sut.StatusCategory.Should().Be(StatusCategory.Done);
        sut.StatusTransitions.Should().BeEmpty();
    }

    [Fact]
    public void CorrectDates_ShouldCarryBothEndsOfEachChange()
    {
        // Arrange
        var sut = _faker
            .WithTargetDate(new LocalDate(2026, 9, 16))
            .WithReleasedAt(Instant.FromUtc(2026, 9, 18, 2, 30))
            .WithStatusCategory(StatusCategory.Done)
            .Generate();

        // Act
        var result = sut.CorrectDates(null, Instant.FromUtc(2026, 9, 17, 2, 30), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = sut.DomainEvents.OfType<PackageDatesCorrectedEventV2>().Should().ContainSingle().Subject;
        raised.Id.Should().Be(sut.Id);
        raised.Version.Should().Be(sut.Version);
        raised.FromTargetDate.Should().Be(new LocalDate(2026, 9, 16));
        raised.ToTargetDate.Should().BeNull();
        raised.FromReleasedAt.Should().Be(Instant.FromUtc(2026, 9, 18, 2, 30));
        raised.ToReleasedAt.Should().Be(Instant.FromUtc(2026, 9, 17, 2, 30));
    }

    [Fact]
    public void CorrectDates_ShouldCorrectTheTargetDate_WhenNotYetReleased()
    {
        // Arrange
        var sut = _faker.WithTargetDate(new LocalDate(2026, 9, 16)).Generate();

        // Act
        var result = sut.CorrectDates(new LocalDate(2026, 9, 23), null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.TargetDate.Should().Be(new LocalDate(2026, 9, 23));
        sut.ReleasedAt.Should().BeNull();
        sut.DomainEvents.Should().ContainSingle(e => e is PackageDatesCorrectedEventV2);
    }

    [Fact]
    public void CorrectDates_ShouldSucceedWithoutRaisingAnEvent_WhenNothingChanged()
    {
        // Arrange
        var sut = _faker
            .WithTargetDate(new LocalDate(2026, 9, 16))
            .WithReleasedAt(Instant.FromUtc(2026, 9, 18, 2, 30))
            .WithStatusCategory(StatusCategory.Done)
            .Generate();

        // Act
        var result = sut.CorrectDates(
            new LocalDate(2026, 9, 16), Instant.FromUtc(2026, 9, 18, 2, 30), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.DomainEvents.Should().NotContain(e => e is PackageDatesCorrectedEventV2);
    }

    [Fact]
    public void CorrectDates_ShouldFail_WhenClearingTheReleasedMoment()
    {
        // Arrange
        var sut = _faker
            .WithReleasedAt(Instant.FromUtc(2026, 9, 18, 2, 30))
            .WithStatusCategory(StatusCategory.Done)
            .Generate();

        // Act
        var result = sut.CorrectDates(null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        // Clearing it would unlock the manifest of a package that already shipped.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A released package cannot have its released moment removed. Send the released moment with the correction.");
        sut.ReleasedAt.Should().Be(Instant.FromUtc(2026, 9, 18, 2, 30));
    }

    [Fact]
    public void CorrectDates_ShouldFail_WhenAddingAReleasedMomentToAnUnreleasedPackage()
    {
        // Arrange
        var sut = _faker.Generate();

        // Act
        var result = sut.CorrectDates(null, Instant.FromUtc(2026, 9, 18, 2, 30), EventActor.System, _dateTimeProvider.Now);

        // Assert
        // A released moment alone would lock the manifest and block MarkReleased while the status stays put.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Mark the package released instead");
        sut.ReleasedAt.Should().BeNull();
    }

    [Fact]
    public void CorrectDates_ShouldFail_WhenWithdrawn()
    {
        // Arrange
        var sut = _faker.WithReleasedAt(Instant.FromUtc(2026, 9, 18, 2, 30)).AsWithdrawn().Generate();

        // Act
        var result = sut.CorrectDates(null, Instant.FromUtc(2026, 9, 17, 2, 30), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A withdrawn package cannot have its dates corrected.");
    }

    #endregion CorrectDates

    #region Withdraw

    [Fact]
    public void Withdraw_ShouldMoveToRemovedAndRaiseEvent()
    {
        // Arrange
        var sut = _faker.Generate();

        // Act
        var result = sut.Withdraw("Coordinated rollback.", StatusRefFactory.Withdrawn(), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.StatusCategory.Should().Be(StatusCategory.Removed);
        sut.DomainEvents.OfType<PackageWithdrawnEvent>().Single().Reason.Should().Be("Coordinated rollback.");
    }

    #endregion Withdraw

    #region Delete

    [Fact]
    public void Delete_ShouldRaisePackageDeletedEvent()
    {
        // Arrange
        var sut = _faker.Generate();
        sut.ClearDomainEvents();

        // Act
        sut.Delete(EventActor.System, _dateTimeProvider.Now);

        // Assert
        var deleted = sut.DomainEvents.OfType<PackageDeletedEvent>().Should().ContainSingle().Subject;
        deleted.Id.Should().Be(sut.Id);
        deleted.Key.Should().Be(sut.Key);
        deleted.Version.Should().Be(sut.Version);
    }

    #endregion Delete

    #region Restricted workflows

    private ReleasePackage AssembledUnder(StatusWorkflow workflow)
    {
        var package = ReleasePackage.Create(
            "2026.07", null, null, Manifest(changed: 1, carriedForward: 0), DeliveryWorkflowFactory.Initial(workflow), EventActor.System, _dateTimeProvider.Now).Value;
        package.ClearDomainEvents();

        return package;
    }

    [Fact]
    public void Withdraw_ShouldBeRefused_ForAReleasedPackage_WhenTheWorkflowLeavesOutReleasedToWithdrawn()
    {
        // Arrange
        var workflow = DeliveryWorkflowFactory.DeclaredMovesExcept(ProductWorkflowOwners.ReleasePackage, ("Released", "Withdrawn"));
        var sut = AssembledUnder(workflow);
        var at = _dateTimeProvider.Now;
        sut.MarkReleased(at, DeliveryWorkflowFactory.Ref(workflow, ProductStatusAlias.Released), EventActor.System, at).IsSuccess.Should().BeTrue();
        sut.ClearDomainEvents();

        // Act
        var result = sut.Withdraw(null, DeliveryWorkflowFactory.Ref(workflow, ProductStatusAlias.Withdrawn), EventActor.System, at);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The workflow does not allow a move from 'Released' to 'Withdrawn'.");
        sut.StatusName.Should().Be("Released");
        sut.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Withdraw_ShouldSucceed_BeforeRelease_UnderAWorkflowWithOnlyTheRequiredMoves()
    {
        // Arrange
        // Without Ready, which no required move leaves, so the required moves alone can publish.
        var workflow = DeliveryWorkflowFactory.Seeded(ProductWorkflowOwners.ReleasePackage);
        workflow.RemoveStatus(DeliveryWorkflowFactory.StatusId(workflow, "Ready"), EventActor.System, _dateTimeProvider.Now);
        DeliveryWorkflowFactory.Published(
            DeliveryWorkflowFactory.Restricted(workflow, DeliveryWorkflowFactory.DeclaredMoves(workflow, requiredOnly: true)));
        var sut = AssembledUnder(workflow);

        // Act
        var result = sut.Withdraw(null, DeliveryWorkflowFactory.Ref(workflow, ProductStatusAlias.Withdrawn), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        sut.StatusName.Should().Be("Withdrawn");
    }

    #endregion Restricted workflows
}
