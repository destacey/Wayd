using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Domain.Tests.Sut.ModuleManagement;

public sealed class ModulesTests
{
    [Fact]
    public void All_ShouldHaveUniqueKebabCaseNames()
    {
        // Act
        var names = Modules.All.Select(m => m.Name).ToList();

        // Assert
        names.Should().OnlyHaveUniqueItems();
        names.Should().AllSatisfy(n => n.Should().MatchRegex("^[a-z0-9]+(-[a-z0-9]+)*$").And.HaveLength(n.Length).And.NotBeNullOrWhiteSpace());
        names.Should().AllSatisfy(n => n.Length.Should().BeLessThanOrEqualTo(ModuleSwitch.NameMaxLength));
    }

    [Fact]
    public void All_ShouldMatchTheirConstantNames()
    {
        // Act
        var names = Modules.All.Select(m => m.Name);

        // Assert
        names.Should().BeEquivalentTo([Modules.Names.ProductManagement, Modules.Names.DemandManagement]);
    }

    [Fact]
    public void All_ShouldEachClaimADifferentFlagGroup()
    {
        // Act
        var groups = Modules.All.Select(m => m.FlagGroup);

        // Assert
        groups.Should().OnlyHaveUniqueItems("a flag belongs to at most one module");
    }

    [Fact]
    public void All_ShouldRequireOnlyDeclaredModules_AndNeverThemselves()
    {
        // Act
        var invalid = Modules.All
            .SelectMany(m => m.RequiredModules.Select(r => (Module: m.Name, Required: r)))
            .Where(p => Modules.Find(p.Required) is null || p.Required == p.Module);

        // Assert
        invalid.Should().BeEmpty();
    }

    [Fact]
    public void All_ShouldRequireNothingInACycle()
    {
        // Arrange
        bool Reaches(ModuleDefinition from, string target, HashSet<string> seen) =>
            from.RequiredModules.Any(r => r == target || (seen.Add(r) && Reaches(Modules.Find(r)!, target, seen)));

        // Act
        var cyclic = Modules.All.Where(m => Reaches(m, m.Name, [])).Select(m => m.Name);

        // Assert
        cyclic.Should().BeEmpty();
    }

    [Fact]
    public void All_ShouldBeDescribed()
    {
        // Act
        var undescribed = Modules.All.Where(m => string.IsNullOrWhiteSpace(m.DisplayName) || string.IsNullOrWhiteSpace(m.Description) || string.IsNullOrWhiteSpace(m.Code));

        // Assert
        undescribed.Should().BeEmpty();
    }

    [Fact]
    public void Find_ShouldIgnoreCase_AndAnswerNullForAnUnknownKey()
    {
        // Act
        var found = Modules.Find("PRODUCT-MANAGEMENT");
        var missing = Modules.Find("no-such-module");

        // Assert
        found.Should().BeSameAs(Modules.ProductManagement);
        missing.Should().BeNull();
    }
}
