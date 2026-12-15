using FluentValidation.TestHelper;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Web.Api.Models.Admin.SystemSettings;

namespace Wayd.Web.Api.Tests.Sut.Models.Admin.SystemSettings;

public sealed class SetTeamMetricDefaultsRequestValidatorTests
{
    private readonly SetTeamMetricDefaultsRequestValidator _validator = new();

    [Fact]
    public void MetricsNamedOnce_Pass()
    {
        // Arrange
        var request = new SetTeamMetricDefaultsRequest { Metrics = ["work.team-throughput", "work.team-cycle-time"] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void NoMetrics_Fails()
    {
        // Arrange
        var request = new SetTeamMetricDefaultsRequest { Metrics = [] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Metrics).WithErrorMessage("A default set holds at least 1 metric.");
    }

    [Fact]
    public void MissingMetrics_FailsWithoutThrowing()
    {
        // Arrange
        var request = new SetTeamMetricDefaultsRequest { Metrics = null! };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Metrics);
    }

    [Theory]
    [InlineData("WORK.team-throughput")]
    [InlineData(" work.team-throughput ")]
    public void AMetricNamedTwice_Fails(string again)
    {
        // Arrange
        var request = new SetTeamMetricDefaultsRequest { Metrics = ["work.team-throughput", again] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Metrics).WithErrorMessage("A default set names each metric once.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("a-code-that-is-longer-than-sixty-four-characters-which-no-metric-code-may-be")]
    public void ABlankOrOverlongCode_Fails(string code)
    {
        // Arrange
        var request = new SetTeamMetricDefaultsRequest { Metrics = ["work.team-throughput", code] };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor("Metrics[1]");
    }

    [Fact]
    public void ToSetTeamMetricDefaultsCommand_CarriesTheMethodologyAndMetricsInOrder()
    {
        // Arrange
        var request = new SetTeamMetricDefaultsRequest { Metrics = ["work.team-throughput", "work.team-cycle-time"] };

        // Act
        var command = request.ToSetTeamMetricDefaultsCommand(Methodology.Kanban);

        // Assert
        Assert.Equal(Methodology.Kanban, command.Methodology);
        Assert.Equal(["work.team-throughput", "work.team-cycle-time"], command.Metrics);
    }
}
