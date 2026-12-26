using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;

namespace Wayd.Common.Domain.Tests.Sut.BusinessOrganizations;

public sealed class BusinessOrganizationTypeTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 11, 16, 9, 30);
    private static readonly EventActor Actor = EventActor.User("user-1", Guid.NewGuid());

    private static BusinessOrganizationType NewType(string name = "Division", int order = 1)
    {
        var type = BusinessOrganizationType.Create(name, null, order, Actor, Now).Value;
        type.ClearDomainEvents();
        return type;
    }

    [Fact]
    public void Create_ShouldDefineAnActiveType_AndRaiseCreated()
    {
        // Arrange — nothing

        // Act
        var result = BusinessOrganizationType.Create(" Department ", " A unit of a division ", 2, Actor, Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var type = result.Value;
        type.Name.Should().Be("Department");
        type.IsActive.Should().BeTrue();
        var created = type.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationTypeCreatedEvent>().Subject;
        (created.Name, created.Description, created.Order).Should().Be(("Department", "A unit of a division", 2));
    }

    [Fact]
    public void Create_ShouldFail_WithANameTooLong()
    {
        // Arrange
        var name = new string('x', BusinessOrganizationType.NameMaxLength + 1);

        // Act
        var result = BusinessOrganizationType.Create(name, null, 0, Actor, Now);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void UpdateDetails_ShouldRaiseBothEnds_OnlyWhenSomethingChanged()
    {
        // Arrange
        var type = NewType();

        // Act
        var unchanged = type.UpdateDetails(" Division ", null, Actor, Now);
        var eventsAfterUnchanged = type.DomainEvents.Count;
        var changed = type.UpdateDetails("Region", "A part of the world", Actor, Now);

        // Assert
        unchanged.IsSuccess.Should().BeTrue();
        eventsAfterUnchanged.Should().Be(0);
        changed.IsSuccess.Should().BeTrue();
        var updated = type.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationTypeDetailsUpdatedEvent>().Subject;
        (updated.PreviousName, updated.Name, updated.Description).Should().Be(("Division", "Region", "A part of the world"));
    }

    [Fact]
    public void Deactivate_AndActivate_ShouldToggle_AndRefuseARepeat()
    {
        // Arrange
        var type = NewType();

        // Act
        var deactivated = type.Deactivate(Actor, Now);
        var deactivatedAgain = type.Deactivate(Actor, Now);
        var activated = type.Activate(Actor, Now);
        var activatedAgain = type.Activate(Actor, Now);

        // Assert
        deactivated.IsSuccess.Should().BeTrue();
        deactivatedAgain.IsFailure.Should().BeTrue();
        activated.IsSuccess.Should().BeTrue();
        activatedAgain.IsFailure.Should().BeTrue();
        type.IsActive.Should().BeTrue();
        type.DomainEvents.Select(e => e.GetType()).Should().Equal(typeof(BusinessOrganizationTypeDeactivatedEvent), typeof(BusinessOrganizationTypeActivatedEvent));
    }

    [Fact]
    public void Reorder_ShouldRaiseOnlyForTheTypesThatMoved()
    {
        // Arrange
        var division = NewType("Division", 1);
        var department = NewType("Department", 2);
        var group = NewType("Group", 3);

        // Act
        var result = BusinessOrganizationType.Reorder([division, department, group], [department.Id, division.Id, group.Id], Actor, Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        (division.Order, department.Order, group.Order).Should().Be((2, 1, 3));
        group.DomainEvents.Should().BeEmpty();
        var moved = department.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationTypeReorderedEvent>().Subject;
        (moved.FromOrder, moved.ToOrder).Should().Be((2, 1));
    }

    [Fact]
    public void Reorder_ShouldFail_WhenTheOrderIsMissingAType()
    {
        // Arrange
        var division = NewType("Division", 1);
        var department = NewType("Department", 2);

        // Act
        var result = BusinessOrganizationType.Reorder([division, department], [department.Id], Actor, Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        (division.Order, department.Order).Should().Be((1, 2));
    }

    [Fact]
    public void Delete_ShouldRaiseDeletedWithTheName()
    {
        // Arrange
        var type = NewType("Group");

        // Act
        type.Delete(Actor, Now);

        // Assert
        type.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationTypeDeletedEvent>()
            .Which.Name.Should().Be("Group");
    }
}
