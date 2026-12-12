using AwesomeAssertions;
using NodaTime;
using Wayd.ProductManagement.Application.Incidents.Commands;

namespace Wayd.ProductManagement.Application.Tests.Sut.Incidents.Commands;

public sealed class UpdateIncidentDetailsCommandValidatorTests
{
    private readonly UpdateIncidentDetailsCommandValidator _sut = new();

    [Fact]
    public void Validate_ShouldRefuse_WhenNoticedAtIsTheDefaultInstant()
    {
        // Arrange — a request that omits noticedAt binds it to the default instant, 1970-01-01
        var command = Command(default);

        // Act
        var result = _sut.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(UpdateIncidentDetailsCommand.NoticedAt))
            .Which.ErrorMessage.Should().Be("When the incident was noticed is required.");
    }

    [Fact]
    public void Validate_ShouldAccept_WhenNoticedAtIsGiven()
    {
        // Arrange
        var command = Command(Instant.FromUtc(2026, 4, 2, 5, 0));

        // Act
        var result = _sut.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    private static UpdateIncidentDetailsCommand Command(Instant noticedAt) =>
        new(Guid.CreateVersion7(), "Checkout unavailable", null, null, null, Guid.CreateVersion7(), noticedAt, null, null,
            [], Guid.CreateVersion7());
}
