using AwesomeAssertions;
using Wayd.ProductManagement.Domain.Models;

namespace Wayd.ProductManagement.Domain.Tests.Sut.Models;

public sealed class IncidentSeveritySetTests
{
    private static IReadOnlyList<(string Name, string? Color)> Levels(params string[] names) =>
        names.Select(n => (n, (string?)null)).ToList();

    [Fact]
    public void CreateCustom_WithDuplicateLevelNames_Fails()
    {
        // Arrange — names differ only by case and surrounding space, which the unique index treats as equal
        var levels = Levels("High", " high ");

        // Act
        var result = IncidentSeveritySet.CreateCustom("Custom", null, levels);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Level names must be unique within a severity set.");
    }

    [Fact]
    public void CreateCustom_WithTwoLevels_Succeeds()
    {
        // Act
        var result = IncidentSeveritySet.CreateCustom("Custom", null, Levels("A", "B"));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Levels.Should().HaveCount(2);
        result.Value.Levels[0].SortOrder.Should().Be(0);
        result.Value.Levels[0].Color.Should().Be(IncidentSeverityLevel.DefaultColorForSortOrder(0));
    }

    [Fact]
    public void UpdateDetails_OnSystemSet_Fails()
    {
        // Arrange
        var set = IncidentSeveritySet.CreateSystem("SEV", null, Levels("SEV-1", "SEV-2")).Value;

        // Act
        var result = set.UpdateDetails("Other", null);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void ReplaceLevels_WhenTwoLevelsSwapNames_FailsAndChangesNothing()
    {
        // Arrange
        var set = IncidentSeveritySet.CreateCustom("Custom", null, Levels("A", "B", "C")).Value;
        var (a, b) = (set.Levels[0], set.Levels[1]);

        // Act
        var result = set.ReplaceLevels(
            [(a.Id, "B", a.Color), (b.Id, "A", b.Color), (set.Levels[2].Id, "Renamed", set.Levels[2].Color)],
            new HashSet<Guid>());

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Levels cannot swap names in one change. Rename one of them to a new name first.");
        set.Levels.Select(l => l.Name).Should().Equal("A", "B", "C");
    }

    [Fact]
    public void ReplaceLevels_WhenRenamesFormAChain_Succeeds()
    {
        // Arrange — B moves to a new name, so A can take B's
        var set = IncidentSeveritySet.CreateCustom("Custom", null, Levels("A", "B")).Value;
        var (a, b) = (set.Levels[0], set.Levels[1]);

        // Act
        var result = set.ReplaceLevels([(a.Id, "B", a.Color), (b.Id, "C", b.Color)], new HashSet<Guid>());

        // Assert
        result.IsSuccess.Should().BeTrue();
        set.Levels.Select(l => l.Name).Should().Equal("B", "C");
    }

    [Fact]
    public void ReplaceLevels_WhenALevelIsUnknown_FailsAndChangesNothing()
    {
        // Arrange
        var set = IncidentSeveritySet.CreateCustom("Custom", null, Levels("A", "B")).Value;
        var unknownId = Guid.NewGuid();

        // Act
        var result = set.ReplaceLevels([(set.Levels[0].Id, "Renamed", set.Levels[0].Color), (unknownId, "X", "#000000")], new HashSet<Guid>());

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Level '{unknownId}' does not belong to this severity set.");
        set.Levels.Select(l => l.Name).Should().Equal("A", "B");
    }

    [Fact]
    public void ReplaceLevels_WhenAddingLevel_KeepsTheNewLevel()
    {
        // Arrange
        var set = IncidentSeveritySet.CreateCustom("Custom", null, Levels("A", "B")).Value;

        // Act
        var result = set.ReplaceLevels(
            [
                (set.Levels[0].Id, "A", set.Levels[0].Color),
                (set.Levels[1].Id, "B", set.Levels[1].Color),
                (null, "C", IncidentSeverityLevel.DefaultColorForSortOrder(2)),
            ],
            new HashSet<Guid>());

        // Assert
        result.IsSuccess.Should().BeTrue();
        set.Levels.Should().HaveCount(3);
        set.Levels.Select(l => l.Name).Should().Equal("A", "B", "C");
    }

    [Fact]
    public void ReplaceLevels_WhenLevelInUse_Fails()
    {
        // Arrange
        var set = IncidentSeveritySet.CreateCustom("Custom", null, Levels("A", "B")).Value;
        var inUse = set.Levels[0].Id;

        // Act
        var result = set.ReplaceLevels(
            [(set.Levels[1].Id, "B", set.Levels[1].Color)],
            new HashSet<Guid> { inUse });

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Deactivate_WhenSelected_Fails()
    {
        // Arrange
        var set = IncidentSeveritySet.CreateCustom("Custom", null, Levels("A", "B")).Value;

        // Act
        var result = set.Deactivate(isSelected: true);

        // Assert
        result.IsFailure.Should().BeTrue();
    }
}
