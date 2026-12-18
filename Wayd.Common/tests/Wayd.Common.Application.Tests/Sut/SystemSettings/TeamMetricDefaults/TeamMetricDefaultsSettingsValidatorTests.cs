using AwesomeAssertions;
using Wayd.Common.Application.SystemSettings.TeamMetricDefaults;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Tests.Sut.SystemSettings.TeamMetricDefaults;

public class TeamMetricDefaultsSettingsValidatorTests
{
    private readonly TeamMetricDefaultsSettingsValidator _sut = new();

    public TeamMetricDefaultsSettingsValidatorTests() => TestTeamMetrics.Register();

    private static TeamMetricDefaultsSettings With(params MethodologyMetricSet[] sets) => new() { Methodologies = sets };

    private static MethodologyMetricSet Set(Methodology methodology, string[] metrics, string[]? excluded = null) =>
        new() { Methodology = methodology, Metrics = metrics, Excluded = excluded ?? [] };

    [Fact]
    public void Validate_AcceptsTheDefaults()
    {
        // Arrange & Act
        var result = _sut.Validate(new TeamMetricDefaultsSettings());

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_AcceptsAChoiceOfMetricsThatApply()
    {
        // Arrange & Act
        var result = _sut.Validate(With(
            Set(Methodology.Kanban, [TestTeamMetrics.Age.Code, TestTeamMetrics.Flow.Code], [TestTeamMetrics.Load.Code]),
            Set(Methodology.Scrum, [TestTeamMetrics.Pace.Code])));

        // Assert
        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors));
    }

    [Fact]
    public void Validate_AcceptsACodeTheCatalogueDoesNotKnow()
    {
        // Arrange & Act
        var result = _sut.Validate(With(Set(Methodology.Kanban, ["test.team-defaults.switched-off", TestTeamMetrics.Flow.Code])));

        // Assert
        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors));
    }

    [Fact]
    public void Validate_RejectsTwoChoicesForOneMethodology()
    {
        // Arrange & Act
        var result = _sut.Validate(With(
            Set(Methodology.Kanban, [TestTeamMetrics.Flow.Code]),
            Set(Methodology.Kanban, [TestTeamMetrics.Load.Code])));

        // Assert
        result.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Choose at most one default set per methodology.");
    }

    [Fact]
    public void Validate_RejectsAnEmptySet()
    {
        // Arrange & Act
        var result = _sut.Validate(With(Set(Methodology.Kanban, [], [TestTeamMetrics.Flow.Code])));

        // Assert
        result.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("A default set holds at least 1 metric.");
    }

    [Theory]
    [InlineData(new[] { "test.team-defaults.flow", "TEST.team-defaults.flow" }, new string[0])]
    [InlineData(new[] { "test.team-defaults.flow" }, new[] { "test.team-defaults.flow" })]
    public void Validate_RejectsAMetricNamedTwice(string[] metrics, string[] excluded)
    {
        // Arrange & Act
        var result = _sut.Validate(With(Set(Methodology.Kanban, metrics, excluded)));

        // Assert
        result.Errors.Should().ContainSingle().Which.ErrorMessage
            .Should().Be("A default set names each metric once, either in the set or left out of it.");
    }

    [Theory]
    [InlineData(new[] { "test.team-defaults.pace" }, new string[0])]
    [InlineData(new[] { "test.team-defaults.flow" }, new[] { "test.team-defaults.pace" })]
    public void Validate_AcceptsAKnownMetricThatNoLongerAppliesToTheMethodology(string[] metrics, string[] excluded)
    {
        // Arrange & Act
        var result = _sut.Validate(With(Set(Methodology.Kanban, metrics, excluded)));

        // Assert
        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_RejectsABlankCode(string? code)
    {
        // Arrange & Act
        var result = _sut.Validate(With(Set(Methodology.Kanban, [TestTeamMetrics.Flow.Code, code!])));

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_RejectsACodeLongerThanACodeMayBe()
    {
        // Arrange & Act
        var result = _sut.Validate(With(Set(Methodology.Kanban, [new string('x', MetricDescriptor.CodeMaxLength + 1)])));

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_RejectsAnUndefinedMethodology()
    {
        // Arrange & Act
        var result = _sut.Validate(With(Set((Methodology)99, ["test.team-defaults.unregistered"])));

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_RejectsMissingListsAsAnEmptySet()
    {
        // Arrange & Act
        var result = _sut.Validate(With(new MethodologyMetricSet { Methodology = Methodology.Kanban, Metrics = null!, Excluded = null! }));

        // Assert
        result.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("A default set holds at least 1 metric.");
    }
}
