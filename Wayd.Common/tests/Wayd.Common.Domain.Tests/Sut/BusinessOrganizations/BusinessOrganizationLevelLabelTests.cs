using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;

namespace Wayd.Common.Domain.Tests.Sut.BusinessOrganizations;

public sealed class BusinessOrganizationLevelLabelTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 11, 16, 9, 30);
    private static readonly EventActor Actor = EventActor.User("user-1", Guid.NewGuid());

    private static BusinessOrganizationLevelLabel NewLabel(string name = "Division", int order = 0)
    {
        var label = BusinessOrganizationLevelLabel.Create(name, null, order, Actor, Now).Value;
        label.ClearDomainEvents();
        return label;
    }

    [Fact]
    public void Create_ShouldDefineAnActiveLabel_AndRaiseCreated()
    {
        // Arrange — nothing

        // Act
        var result = BusinessOrganizationLevelLabel.Create(" Department ", " A unit of a division ", 2, Actor, Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var label = result.Value;
        label.Name.Should().Be("Department");
        label.IsActive.Should().BeTrue();
        var created = label.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationLevelLabelCreatedEvent>().Subject;
        (created.Name, created.Description, created.Order).Should().Be(("Department", "A unit of a division", 2));
    }

    [Fact]
    public void Create_ShouldFail_WithANameTooLong()
    {
        // Arrange
        var name = new string('x', BusinessOrganizationLevelLabel.NameMaxLength + 1);

        // Act
        var result = BusinessOrganizationLevelLabel.Create(name, null, 0, Actor, Now);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void UpdateDetails_ShouldRaiseBothEnds_OnlyWhenSomethingChanged()
    {
        // Arrange
        var label = NewLabel();

        // Act
        var unchanged = label.UpdateDetails(" Division ", null, Actor, Now);
        var eventsAfterUnchanged = label.DomainEvents.Count;
        var changed = label.UpdateDetails("Region", "A part of the world", Actor, Now);

        // Assert
        unchanged.IsSuccess.Should().BeTrue();
        eventsAfterUnchanged.Should().Be(0);
        changed.IsSuccess.Should().BeTrue();
        var updated = label.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationLevelLabelDetailsUpdatedEvent>().Subject;
        (updated.PreviousName, updated.Name, updated.Description).Should().Be(("Division", "Region", "A part of the world"));
    }

    [Fact]
    public void Deactivate_AndActivate_ShouldToggle_AndRefuseARepeat()
    {
        // Arrange
        var label = NewLabel();

        // Act
        var deactivated = label.Deactivate(Actor, Now);
        var deactivatedAgain = label.Deactivate(Actor, Now);
        var activated = label.Activate(Actor, Now);
        var activatedAgain = label.Activate(Actor, Now);

        // Assert
        deactivated.IsSuccess.Should().BeTrue();
        deactivatedAgain.IsFailure.Should().BeTrue();
        activated.IsSuccess.Should().BeTrue();
        activatedAgain.IsFailure.Should().BeTrue();
        label.IsActive.Should().BeTrue();
        label.DomainEvents.Select(e => e.GetType()).Should().Equal(typeof(BusinessOrganizationLevelLabelDeactivatedEvent), typeof(BusinessOrganizationLevelLabelActivatedEvent));
    }

    [Fact]
    public void Reorder_ShouldRaiseOnlyForTheLabelsThatMoved()
    {
        // Arrange
        var division = NewLabel("Division", 0);
        var department = NewLabel("Department", 1);
        var group = NewLabel("Group", 2);

        // Act
        var result = BusinessOrganizationLevelLabel.Reorder([division, department, group], [department.Id, division.Id, group.Id], Actor, Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        (division.Order, department.Order, group.Order).Should().Be((1, 0, 2));
        group.DomainEvents.Should().BeEmpty();
        var moved = department.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationLevelLabelReorderedEvent>().Subject;
        (moved.FromOrder, moved.ToOrder).Should().Be((1, 0));
    }

    [Fact]
    public void Reorder_ShouldFail_WhenTheOrderIsMissingALabel()
    {
        // Arrange
        var division = NewLabel("Division", 0);
        var department = NewLabel("Department", 1);

        // Act
        var result = BusinessOrganizationLevelLabel.Reorder([division, department], [department.Id], Actor, Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        (division.Order, department.Order).Should().Be((0, 1));
    }

    [Fact]
    public void Delete_ShouldRaiseDeletedWithTheName()
    {
        // Arrange
        var label = NewLabel("Group");

        // Act
        label.Delete(Actor, Now);

        // Assert
        label.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationLevelLabelDeletedEvent>()
            .Which.Name.Should().Be("Group");
    }
}
