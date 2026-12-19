using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Scoring;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Tests.Shared.Extensions;

namespace Wayd.Common.Domain.Tests.Sut.Scoring;

public class ScoringModelFamilyTests
{
    private static readonly Instant At = Instant.FromUtc(2026, 1, 15, 9, 30);

    private readonly ScoringModelFaker _faker = new();

    // A family whose version 1 is still a draft, as a save leaves it: keyed, with nothing raised.
    private ScoringModelFamily ProposedFamily()
    {
        var family = _faker.WithKey(7).AsProposedWsjf().Family!;
        family.ClearDomainEvents();
        return family;
    }

    // A family whose version 1 has been activated.
    private ScoringModelFamily ActiveFamily()
    {
        var family = _faker.WithKey(7).AsActiveWsjf().Family!;
        family.ClearDomainEvents();
        return family;
    }

    #region Create

    [Fact]
    public void Create_ShouldCreateAnActiveFamilyWithAProposedVersionOne()
    {
        // Arrange & Act
        var family = ScoringModelFamily.Create("  WSJF ", " Weighted shortest job first. ", EventActor.System, At,
            outputs: [("Score", "S", "1", true)]);

        // Assert
        family.Name.Should().Be("WSJF");
        family.Description.Should().Be("Weighted shortest job first.");
        family.State.Should().Be(ScoringModelFamilyState.Active);

        var version = family.Versions.Should().ContainSingle().Subject;
        version.Version.Should().Be(1);
        version.FamilyId.Should().Be(family.Id);
        version.Family.Should().BeSameAs(family);
        version.Outputs.Should().ContainSingle().Which.Token.Should().Be("S");

        family.Draft.Should().BeSameAs(version);
        family.CurrentVersion.Should().BeNull();
        family.ModelState.Should().Be(ScoringModelState.Proposed);
        family.IsAssignable.Should().BeFalse();
    }

    [Fact]
    public void Create_RaisesCreated_OnceTheFirstSaveAssignsTheKey()
    {
        // Arrange
        var family = ScoringModelFamily.Create("WSJF", "Weighted shortest job first.", EventActor.System, At);
        var version = family.Versions.Single();

        // Act
        family.Update("WSJF v2", "Revised.", EventActor.System, At);

        // Assert
        family.DomainEvents.Should().BeEmpty();

        family.SetPrivate(f => f.Key, 7);
        family.ExecutePostPersistenceActions();

        family.DomainEvents.Select(e => e.GetType()).Should().Equal(
            typeof(ScoringModelFamilyCreatedEvent),
            typeof(ScoringModelFamilyDetailsUpdatedEvent));

        var created = (ScoringModelFamilyCreatedEvent)family.DomainEvents.First();
        created.Id.Should().Be(family.Id);
        created.Key.Should().Be(7);
        created.Name.Should().Be("WSJF", "the creation records the family as it was created, not as edited before the save");
        created.Description.Should().Be("Weighted shortest job first.");
        created.State.Should().Be(ScoringModelFamilyState.Active);
        created.FirstVersionId.Should().Be(version.Id);
    }

    #endregion Create

    #region Model state

    [Fact]
    public void ActivatingTheDraft_MakesItTheCurrentVersionAndTheFamilyAssignable()
    {
        // Arrange
        var family = ProposedFamily();
        var version = family.Versions.Single();

        // Act
        version.RequireFamily().ActivateVersion(version.Id, EventActor.System, At);

        // Assert
        family.CurrentVersion.Should().BeSameAs(version);
        family.Draft.Should().BeNull();
        family.ModelState.Should().Be(ScoringModelState.Active);
        family.IsAssignable.Should().BeTrue();
    }

    [Theory]
    [InlineData(ScoringModelState.Proposed)]
    [InlineData(ScoringModelState.Active)]
    [InlineData(ScoringModelState.Archived)]
    public void InModelState_SelectsTheFamiliesWhoseModelStateMatches(ScoringModelState state)
    {
        // Arrange
        var proposed = ProposedFamily();
        var active = ActiveFamily();
        var archived = ActiveFamily();
        archived.Archive(EventActor.System, At);
        ScoringModelFamily[] families = [proposed, active, archived];

        // Act
        var selected = families.AsQueryable().Where(ScoringModelFamily.InModelState(state)).ToList();

        // Assert
        selected.Should().ContainSingle().Which.ModelState.Should().Be(state);
    }

    [Fact]
    public void Assignable_SelectsOnlyActiveFamiliesWithACurrentVersion()
    {
        // Arrange
        var active = ActiveFamily();
        var archived = ActiveFamily();
        archived.Archive(EventActor.System, At);
        ScoringModelFamily[] families = [ProposedFamily(), active, archived];

        // Act
        var selected = families.AsQueryable().Where(ScoringModelFamily.Assignable).ToList();

        // Assert
        selected.Should().ContainSingle().Which.Should().BeSameAs(active);
    }

    #endregion Model state

    #region Update

    [Fact]
    public void Update_RaisesDetailsUpdated_CarryingWhatItReplaced()
    {
        // Arrange
        var family = ActiveFamily();
        var previous = new ScoringModelFamilyDetails(family.Name, family.Description);

        // Act
        var result = family.Update("WSJF v2", "Revised.", EventActor.System, At);

        // Assert
        result.IsSuccess.Should().BeTrue();
        family.Name.Should().Be("WSJF v2");
        var updated = family.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelFamilyDetailsUpdatedEvent>().Subject;
        updated.Id.Should().Be(family.Id);
        updated.Key.Should().Be(7);
        updated.Name.Should().Be("WSJF v2");
        updated.Description.Should().Be("Revised.");
        updated.Previous.Should().Be(previous);
    }

    [Fact]
    public void Update_WithDetailsThatMatchOnceTrimmed_RaisesNothing()
    {
        // Arrange
        var family = ProposedFamily();

        // Act
        var result = family.Update($"{family.Name}  ", $" {family.Description}", EventActor.System, At);

        // Assert
        result.IsSuccess.Should().BeTrue();
        family.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Update_WhenArchived_FailsAndChangesNothing()
    {
        // Arrange
        var family = ActiveFamily();
        family.Archive(EventActor.System, At);
        family.ClearDomainEvents();
        var name = family.Name;

        // Act
        var result = family.Update("Renamed", "Revised.", EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        family.Name.Should().Be(name);
        family.DomainEvents.Should().BeEmpty();
    }

    #endregion Update

    #region Archive

    [Fact]
    public void Archive_ArchivesTheFamilyAndRaisesArchived()
    {
        // Arrange
        var family = ActiveFamily();

        // Act
        var result = family.Archive(EventActor.System, At);

        // Assert
        result.IsSuccess.Should().BeTrue();
        family.State.Should().Be(ScoringModelFamilyState.Archived);
        family.ModelState.Should().Be(ScoringModelState.Archived);
        family.IsAssignable.Should().BeFalse();
        family.CurrentVersion!.State.Should().Be(ScoringModelVersionState.Active, "portfolios and desks keep scoring with it");
        var archived = family.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelFamilyArchivedEvent>().Subject;
        archived.Id.Should().Be(family.Id);
        archived.Key.Should().Be(7);
    }

    [Fact]
    public void Archive_WithoutAnActivatedVersion_FailsAndRaisesNothing()
    {
        // Arrange
        var family = ProposedFamily();

        // Act
        var result = family.Archive(EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        family.State.Should().Be(ScoringModelFamilyState.Active);
        family.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Archive_WhenAlreadyArchived_FailsAndRaisesNothing()
    {
        // Arrange
        var family = ActiveFamily();
        family.Archive(EventActor.System, At);
        family.ClearDomainEvents();

        // Act
        var result = family.Archive(EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        family.DomainEvents.Should().BeEmpty();
    }

    #endregion Archive

    #region Delete

    [Fact]
    public void Delete_RaisesTheDeletionOfTheFamilyAndItsDraft()
    {
        // Arrange
        var family = ProposedFamily();
        var version = family.Versions.Single();

        // Act
        var result = family.Delete(EventActor.System, At);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var deleted = family.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelFamilyDeletedEvent>().Subject;
        deleted.Id.Should().Be(family.Id);
        deleted.Key.Should().Be(7);
        deleted.Name.Should().Be(family.Name);

        var versionDeleted = version.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelDeletedEventV2>().Subject;
        versionDeleted.Id.Should().Be(version.Id);
        versionDeleted.Key.Should().Be(version.Key);
        versionDeleted.FamilyId.Should().Be(family.Id);
        versionDeleted.Version.Should().Be(1);
    }

    [Fact]
    public void Delete_WhenAVersionWasActivated_FailsAndRaisesNothing()
    {
        // Arrange
        var family = ActiveFamily();
        var version = family.Versions.Single();

        // Act
        var result = family.Delete(EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        family.CanBeDeleted().Should().BeFalse();
        family.DomainEvents.Should().BeEmpty();
        version.DomainEvents.Should().BeEmpty();
    }

    #endregion Delete

    #region Versions

    // An active family with a draft version 2 copied from its version 1, both keyed as a save leaves them.
    private (ScoringModelFamily Family, ScoringModel Current, ScoringModel Draft) FamilyWithDraft()
    {
        var family = ActiveFamily();
        var current = family.CurrentVersion!;
        var draft = family.CreateVersion("Revised", EventActor.System, At).Value;
        draft.SetPrivate(v => v.Key, 99);
        draft.ClearPostPersistenceActions();
        family.ClearDomainEvents();
        return (family, current, draft);
    }

    [Fact]
    public void CreateVersion_CopiesTheCurrentVersionAsTheNextDraft()
    {
        // Arrange
        var family = ActiveFamily();
        var current = family.CurrentVersion!;

        // Act
        var result = family.CreateVersion(" Added Strategic Fit ", EventActor.System, At);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var draft = result.Value;
        draft.Version.Should().Be(2);
        draft.State.Should().Be(ScoringModelVersionState.Proposed);
        draft.ChangeNote.Should().Be("Added Strategic Fit");
        draft.FamilyId.Should().Be(family.Id);
        family.Draft.Should().BeSameAs(draft);
        family.CurrentVersion.Should().BeSameAs(current);

        draft.Scales.Select(s => (s.Name, s.Order, Levels: string.Join(",", s.Levels.OrderBy(l => l.Order).Select(l => $"{l.Label}={l.Value}"))))
            .Should().Equal(current.Scales.Select(s => (s.Name, s.Order, Levels: string.Join(",", s.Levels.OrderBy(l => l.Order).Select(l => $"{l.Label}={l.Value}")))));
        draft.Criteria.Select(c => (c.Name, c.Token, c.Description, c.Weight, c.Order))
            .Should().Equal(current.Criteria.Select(c => (c.Name, c.Token, c.Description, c.Weight, c.Order)));
        draft.Outputs.Select(o => (o.Name, o.Token, o.Formula, o.IsPrimary, o.Order))
            .Should().Equal(current.Outputs.Select(o => (o.Name, o.Token, o.Formula, o.IsPrimary, o.Order)));
    }

    [Fact]
    public void CreateVersion_GivesTheCopyItsOwnIds_WithCriteriaOnTheCopiedScales()
    {
        // Arrange
        var family = ActiveFamily();
        var current = family.CurrentVersion!;

        // Act
        var draft = family.CreateVersion(null, EventActor.System, At).Value;

        // Assert
        draft.Id.Should().NotBe(current.Id);
        draft.Scales.Select(s => s.Id).Should().NotIntersectWith(current.Scales.Select(s => s.Id));
        draft.Scales.SelectMany(s => s.Levels).Select(l => l.Id).Should().NotIntersectWith(current.Scales.SelectMany(s => s.Levels).Select(l => l.Id));
        draft.Criteria.Select(c => c.Id).Should().NotIntersectWith(current.Criteria.Select(c => c.Id));
        draft.Outputs.Select(o => o.Id).Should().NotIntersectWith(current.Outputs.Select(o => o.Id));
        draft.Criteria.Should().AllSatisfy(c => draft.Scales.Select(s => (Guid?)s.Id).Should().Contain(c.ScaleId));
        draft.Criteria.Concat(current.Criteria).Should().AllSatisfy(c => c.ScaleId.Should().NotBeNull());
    }

    [Fact]
    public void CreateVersion_RaisesCreatedWithTheVersionItWasCopiedFrom_OnceTheSaveAssignsTheKey()
    {
        // Arrange
        var family = ActiveFamily();
        var current = family.CurrentVersion!;

        // Act
        var draft = family.CreateVersion("Revised", EventActor.System, At).Value;

        // Assert
        draft.DomainEvents.Should().BeEmpty();

        draft.SetPrivate(v => v.Key, 99);
        draft.ExecutePostPersistenceActions();

        var created = draft.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelCreatedEventV2>().Subject;
        created.Id.Should().Be(draft.Id);
        created.Key.Should().Be(99);
        created.FamilyId.Should().Be(family.Id);
        created.Version.Should().Be(2);
        created.CopiedFromId.Should().Be(current.Id);
        created.ChangeNote.Should().Be("Revised");
        created.Criteria.Select(c => c.Token).Should().Equal(current.Criteria.OrderBy(c => c.Order).Select(c => c.Token));
    }

    [Fact]
    public void CreateVersion_NumbersAfterTheHighestVersion()
    {
        // Arrange
        var (family, _, draft) = FamilyWithDraft();
        family.ActivateVersion(draft.Id, EventActor.System, At);

        // Act
        var third = family.CreateVersion(null, EventActor.System, At);

        // Assert
        third.Value.Version.Should().Be(3);
    }

    [Fact]
    public void CreateVersion_AdvancesTheRevision()
    {
        // Arrange
        var family = ActiveFamily();
        var revision = family.Revision;

        // Act
        family.CreateVersion(null, EventActor.System, At);

        // Assert
        family.Revision.Should().BeGreaterThan(revision);
    }

    [Fact]
    public void CreateVersion_IsRefusedWhileADraftExists()
    {
        // Arrange
        var (family, _, _) = FamilyWithDraft();

        // Act
        var result = family.CreateVersion(null, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The scoring model already has a draft version.");
        family.Versions.Should().HaveCount(2);
    }

    [Fact]
    public void CreateVersion_IsRefusedBeforeAVersionIsActivated()
    {
        // Arrange
        var family = ProposedFamily();

        // Act
        var result = family.CreateVersion(null, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A scoring model needs an active version before a new one can be created; edit its draft instead.");
        family.Versions.Should().ContainSingle();
    }

    [Fact]
    public void CreateVersion_IsRefusedOnAnArchivedFamily()
    {
        // Arrange
        var family = ActiveFamily();
        family.Archive(EventActor.System, At);

        // Act
        var result = family.CreateVersion(null, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Archived scoring models cannot have new versions.");
        family.Versions.Should().ContainSingle();
    }

    [Fact]
    public void ActivateVersion_SupersedesTheVersionItReplaces()
    {
        // Arrange
        var (family, current, draft) = FamilyWithDraft();
        current.ClearDomainEvents();

        // Act
        var result = family.ActivateVersion(draft.Id, EventActor.System, At);

        // Assert
        result.IsSuccess.Should().BeTrue();
        draft.State.Should().Be(ScoringModelVersionState.Active);
        current.State.Should().Be(ScoringModelVersionState.Superseded);
        family.CurrentVersion.Should().BeSameAs(draft);
        family.Draft.Should().BeNull();
        family.ModelState.Should().Be(ScoringModelState.Active);

        draft.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelActivatedEvent>()
            .Which.Id.Should().Be(draft.Id);
        var superseded = current.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelSupersededEvent>().Subject;
        superseded.Id.Should().Be(current.Id);
        superseded.Key.Should().Be(current.Key);
        superseded.SupersededById.Should().Be(draft.Id);
    }

    [Fact]
    public void ActivateVersion_AdvancesTheRevision()
    {
        // Arrange
        var (family, _, draft) = FamilyWithDraft();
        var revision = family.Revision;

        // Act
        family.ActivateVersion(draft.Id, EventActor.System, At);

        // Assert
        family.Revision.Should().BeGreaterThan(revision);
    }

    [Fact]
    public void ActivateVersion_LeavesTheCurrentVersionActive_WhenTheDraftCannotBeActivated()
    {
        // Arrange
        var (family, current, draft) = FamilyWithDraft();
        foreach (var output in draft.Outputs.OrderByDescending(o => o.Order).ToList())
        {
            draft.RemoveOutput(output.Id, EventActor.System, At).IsSuccess.Should().BeTrue();
        }

        // Act
        var result = family.ActivateVersion(draft.Id, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        current.State.Should().Be(ScoringModelVersionState.Active);
        draft.State.Should().Be(ScoringModelVersionState.Proposed);
        family.CurrentVersion.Should().BeSameAs(current);
    }

    [Fact]
    public void ActivateVersion_IsRefusedForTheCurrentVersion()
    {
        // Arrange
        var family = ActiveFamily();
        var current = family.CurrentVersion!;

        // Act
        var result = family.ActivateVersion(current.Id, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only proposed scoring models can be activated.");
        current.State.Should().Be(ScoringModelVersionState.Active);
    }

    [Fact]
    public void ActivateVersion_IsRefusedForAnotherFamilysVersion()
    {
        // Arrange
        var family = ProposedFamily();
        var other = ProposedFamily().Versions.Single();

        // Act
        var result = family.ActivateVersion(other.Id, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The version does not belong to this scoring model.");
        other.State.Should().Be(ScoringModelVersionState.Proposed);
    }

    [Fact]
    public void ActivateVersion_IsRefusedOnAnArchivedFamily()
    {
        // Arrange
        var family = ActiveFamily();
        family.Archive(EventActor.System, At);

        // Act
        var result = family.ActivateVersion(family.CurrentVersion!.Id, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Archived scoring models cannot have a version activated.");
    }

    [Fact]
    public void DeleteVersion_RemovesTheDraftAndRaisesItsDeletion()
    {
        // Arrange
        var (family, current, draft) = FamilyWithDraft();
        var revision = family.Revision;

        // Act
        var result = family.DeleteVersion(draft.Id, EventActor.System, At);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(draft);
        family.Versions.Should().ContainSingle().Which.Should().BeSameAs(current);
        family.Draft.Should().BeNull();
        family.Revision.Should().BeGreaterThan(revision);

        var deleted = draft.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelDeletedEventV2>().Subject;
        deleted.Id.Should().Be(draft.Id);
        deleted.FamilyId.Should().Be(family.Id);
        deleted.Version.Should().Be(2);

        var versionDeleted = family.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ScoringModelVersionDeletedEvent>().Subject;
        versionDeleted.Id.Should().Be(family.Id);
        versionDeleted.Key.Should().Be(family.Key);
        versionDeleted.VersionId.Should().Be(draft.Id);
        versionDeleted.Version.Should().Be(2);
    }

    [Fact]
    public void DeleteVersion_IsRefusedForTheCurrentVersion()
    {
        // Arrange
        var (family, current, _) = FamilyWithDraft();

        // Act
        var result = family.DeleteVersion(current.Id, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only a draft version can be deleted.");
        family.Versions.Should().HaveCount(2);
        current.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void DeleteVersion_IsRefusedForTheOnlyVersion()
    {
        // Arrange
        var family = ProposedFamily();
        var draft = family.Versions.Single();

        // Act
        var result = family.DeleteVersion(draft.Id, EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("This is the scoring model's only version; delete the scoring model instead.");
        family.Versions.Should().ContainSingle();
        draft.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Archive_IsRefusedWhileADraftExists()
    {
        // Arrange
        var (family, _, _) = FamilyWithDraft();

        // Act
        var result = family.Archive(EventActor.System, At);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Delete the scoring model's draft version before archiving it.");
        family.State.Should().Be(ScoringModelFamilyState.Active);
        family.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Update_AdvancesTheRevision_OnlyWhenSomethingChanged()
    {
        // Arrange
        var family = ActiveFamily();
        var revision = family.Revision;

        // Act
        family.Update(family.Name, family.Description, EventActor.System, At);
        var unchanged = family.Revision;
        family.Update("Renamed", family.Description, EventActor.System, At);

        // Assert
        unchanged.Should().Be(revision);
        family.Revision.Should().BeGreaterThan(revision);
    }

    #endregion Versions
}
