using AwesomeAssertions;
using NodaTime;
using Wayd.Web.Api.Models.ProductManagement.Incidents;

namespace Wayd.Web.Api.Tests.Sut.Models.ProductManagement.Incidents;

/// <summary>
/// The shape the API rejects before the command is dispatched.
/// </summary>
public sealed class UpdateIncidentDetailsRequestValidatorTests
{
    private readonly UpdateIncidentDetailsRequestValidator _sut = new();

    [Fact]
    public void Validate_ShouldRejectAnOmittedNoticedAt()
    {
        // Arrange — noticedAt left out of the body binds to the default instant, 1970-01-01
        var request = Request();

        // Act
        var result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(error => error.PropertyName == nameof(UpdateIncidentDetailsRequest.NoticedAt))
            .Which.ErrorMessage.Should().Be("When the incident was noticed is required.");
    }

    [Fact]
    public void Validate_ShouldAcceptAGivenNoticedAt()
    {
        // Arrange
        var request = Request();
        request.NoticedAt = Instant.FromUtc(2026, 4, 2, 5, 0);

        // Act
        var result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    private static UpdateIncidentDetailsRequest Request() => new()
    {
        Id = Guid.CreateVersion7(),
        Title = "Checkout unavailable",
        SeverityLevelId = Guid.CreateVersion7(),
        ReportedByEmployeeId = Guid.CreateVersion7(),
    };
}
