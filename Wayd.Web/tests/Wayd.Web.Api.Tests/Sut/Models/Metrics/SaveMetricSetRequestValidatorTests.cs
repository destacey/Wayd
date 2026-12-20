using AwesomeAssertions;
using FluentValidation.TestHelper;
using Wayd.Common.Domain.Metrics;
using Wayd.Web.Api.Models.Metrics;

namespace Wayd.Web.Api.Tests.Sut.Models.Metrics;

public sealed class SaveMetricSetRequestValidatorTests
{
    private readonly SaveMetricSetRequestValidator _validator = new();

    private static MetricChoiceRequest Choice(string code, MetricWindowRequest? window = null) => new() { Code = code, Window = window };

    [Fact]
    public void MetricsNamedOnce_Pass()
    {
        // Arrange
        var request = new SaveMetricSetRequest
        {
            Metrics = [Choice("work.team-throughput", new MetricWindowRequest { Length = 30, Unit = MetricWindowUnit.Days }), Choice("work.team-cycle-time")],
        };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void NoMetrics_Fails()
    {
        // Arrange
        var request = new SaveMetricSetRequest { Metrics = [] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Metrics).WithErrorMessage(MetricErrors.SetEmpty);
    }

    [Fact]
    public void TooManyMetrics_Fails()
    {
        // Arrange
        var request = new SaveMetricSetRequest { Metrics = [.. Enumerable.Range(1, MetricSet.MaxMetrics + 1).Select(i => Choice($"test.metric-{i}"))] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Metrics).WithErrorMessage(MetricErrors.SetTooLong);
    }

    [Fact]
    public void AMetricNamedTwice_Fails()
    {
        // Arrange
        var request = new SaveMetricSetRequest { Metrics = [Choice("work.team-throughput"), Choice(" WORK.team-throughput ")] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Metrics).WithErrorMessage(MetricErrors.MetricRepeated);
    }

    [Theory]
    [InlineData(0, MetricWindowUnit.Days)]
    [InlineData(30, (MetricWindowUnit)99)]
    public void AnInvalidWindow_Fails(int length, MetricWindowUnit unit)
    {
        // Arrange
        var request = new SaveMetricSetRequest { Metrics = [Choice("work.team-throughput", new MetricWindowRequest { Length = length, Unit = unit })] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void ToSaveMetricSetCommand_CarriesEveryMetricInOrder()
    {
        // Arrange
        var subjectId = Guid.NewGuid();
        var request = new SaveMetricSetRequest
        {
            Metrics =
            [
                new MetricChoiceRequest { Code = "b", ShowOnHome = false, Window = new MetricWindowRequest { Length = 14, Unit = MetricWindowUnit.Days } },
                Choice("a"),
            ],
        };

        // Act
        var command = request.ToSaveMetricSetCommand("organization.team", subjectId);

        // Assert
        command.SubjectType.Should().Be("organization.team");
        command.SubjectId.Should().Be(subjectId);
        command.Metrics.Select(m => (m.Code, m.ShowOnHome, m.Window)).Should().Equal(
            ("b", false, new MetricWindow(14, MetricWindowUnit.Days)),
            ("a", true, null));
    }

    [Fact]
    public void ANullMetric_FailsWithoutThrowing()
    {
        // Arrange
        var request = new SaveMetricSetRequest { Metrics = [Choice("work.team-throughput"), null!] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor("Metrics[1]");
    }

    [Fact]
    public void ToInput_ShowsOnHome_WhenLeftOut()
    {
        // Arrange
        var choice = new MetricChoiceRequest { Code = "work.team-throughput" };

        // Act
        var input = choice.ToInput();

        // Assert
        input.ShowOnHome.Should().BeTrue();
    }
}
