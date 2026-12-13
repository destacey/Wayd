using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Domain.Tests.Sut.ModuleManagement;

public sealed class ModuleRequirementsTests
{
    private static readonly ModuleDefinition Teams = Module("teams", "Teams");
    private static readonly ModuleDefinition Work = Module("work", "Work Management", "teams");
    private static readonly ModuleDefinition Planning = Module("planning", "Planning", "teams");
    private static readonly IReadOnlyList<ModuleDefinition> Declared = [Teams, Work, Planning];

    private static ModuleDefinition Module(string name, string displayName, params string[] requires) =>
        new(name, displayName, "A module.", $"Wayd.{name}", FeatureFlagModule.Platform, requires, [], false, false);

    [Fact]
    public void CanTurnOn_ShouldSucceed_WhenEveryRequiredModuleIsOn()
    {
        // Act
        var result = ModuleRequirements.CanTurnOn(Work, new HashSet<string> { "teams" }, Declared);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void CanTurnOn_ShouldNameTheRequiredModule_WhenItIsOff()
    {
        // Act
        var result = ModuleRequirements.CanTurnOn(Work, new HashSet<string>(), Declared);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Work Management requires Teams, which is off. Turn it on first.");
    }

    [Fact]
    public void CanTurnOff_ShouldNameEveryModuleThatIsOnAndRequiresIt()
    {
        // Act
        var result = ModuleRequirements.CanTurnOff(Teams, new HashSet<string> { "teams", "work", "planning" }, Declared);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Work Management and Planning require Teams. Turn them off first.");
    }

    [Fact]
    public void CanTurnOff_ShouldSucceed_WhenWhatRequiresItIsOff()
    {
        // Act
        var result = ModuleRequirements.CanTurnOff(Teams, new HashSet<string> { "teams" }, Declared);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void CanBeOnTogether_ShouldRefuseAModuleWithoutWhatItRequires()
    {
        // Act
        var result = ModuleRequirements.CanBeOnTogether(["work"], Declared);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Work Management requires Teams");
    }

    [Fact]
    public void CanBeOnTogether_ShouldRefuseAnUnknownKey()
    {
        // Act
        var result = ModuleRequirements.CanBeOnTogether(["no-such-module"]);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("'no-such-module'");
    }

    [Fact]
    public void CanBeOnTogether_ShouldAcceptTheDeclaredModules_AllOrNone()
    {
        // Act
        var none = ModuleRequirements.CanBeOnTogether([]);
        var all = ModuleRequirements.CanBeOnTogether([.. Modules.All.Select(m => m.Name)]);

        // Assert
        none.IsSuccess.Should().BeTrue();
        all.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void RequiredBy_ShouldListTheModulesThatDeclareIt()
    {
        // Act
        var dependents = ModuleRequirements.RequiredBy(Teams, Declared);

        // Assert
        dependents.Should().Equal(Work, Planning);
    }
}
