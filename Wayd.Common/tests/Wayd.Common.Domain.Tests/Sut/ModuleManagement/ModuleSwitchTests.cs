using NodaTime;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ModuleManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Domain.Tests.Sut.ModuleManagement;

public sealed class ModuleSwitchTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 13, 12, 0);
    private static readonly EventActor Admin = EventActor.User("admin");

    [Fact]
    public void Seed_ShouldStoreTheStateGiven_UnderAnIdDerivedFromTheKey()
    {
        // Act
        var moduleSwitch = ModuleSwitch.Seed(Modules.ProductManagement, true, EventActor.System, Now);

        // Assert
        moduleSwitch.Id.Should().Be(ModuleSwitch.IdFor(Modules.Names.ProductManagement));
        moduleSwitch.Name.Should().Be(Modules.Names.ProductManagement);
        moduleSwitch.IsEnabled.Should().BeTrue();
        moduleSwitch.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ModuleSwitchSeededEvent>()
            .Which.IsEnabled.Should().BeTrue();
    }

    [Fact]
    public void IdFor_ShouldIgnoreCase()
    {
        // Act
        var lower = ModuleSwitch.IdFor("demand-management");
        var upper = ModuleSwitch.IdFor("Demand-Management");

        // Assert
        lower.Should().Be(upper);
        lower.Should().NotBe(ModuleSwitch.IdFor("product-management"));
    }

    [Fact]
    public void TurnOn_ShouldRaise_OnlyWhenTheModuleWasOff()
    {
        // Arrange
        var moduleSwitch = ModuleSwitch.Seed(Modules.DemandManagement, false, EventActor.System, Now);
        moduleSwitch.ClearDomainEvents();

        // Act
        var first = moduleSwitch.TurnOn(Admin, Now);
        var second = moduleSwitch.TurnOn(Admin, Now);

        // Assert
        first.Should().BeTrue();
        second.Should().BeFalse();
        moduleSwitch.IsEnabled.Should().BeTrue();
        moduleSwitch.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ModuleTurnedOnEvent>()
            .Which.Actor.Should().Be(Admin);
    }

    [Fact]
    public void TurnOff_ShouldRaise_OnlyWhenTheModuleWasOn()
    {
        // Arrange
        var moduleSwitch = ModuleSwitch.Seed(Modules.DemandManagement, true, EventActor.System, Now);
        moduleSwitch.ClearDomainEvents();

        // Act
        var first = moduleSwitch.TurnOff(Admin, Now);
        var second = moduleSwitch.TurnOff(Admin, Now);

        // Assert
        first.Should().BeTrue();
        second.Should().BeFalse();
        moduleSwitch.IsEnabled.Should().BeFalse();
        moduleSwitch.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ModuleTurnedOffEvent>();
    }
}
