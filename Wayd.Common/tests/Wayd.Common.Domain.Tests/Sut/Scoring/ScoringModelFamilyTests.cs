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
        version.Activate(EventActor.System, At);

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
}
