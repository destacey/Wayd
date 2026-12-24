using FluentValidation.TestHelper;
using NodaTime;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Organization.Application.Teams.Commands;
using Wayd.Organization.Application.Tests.Infrastructure;

namespace Wayd.Organization.Application.Tests.Sut.Teams.Commands;

public sealed class CreateTeamCommandValidatorTests : IDisposable
{
    private static readonly LocalDate _start = new(2026, 2, 1);

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly CreateTeamCommandValidator _validator;

    public CreateTeamCommandValidatorTests() => _validator = new(_dbContext);

    public void Dispose() => _dbContext.Dispose();

    private static CreateTeamCommand Command(Guid? ownerId, LocalDate? ownerStartsOn) =>
        new("Payments", new TeamCode("PAY"), null, _start, ownerId, ownerStartsOn);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Validate_AcceptsAnOwner_WithOrWithoutItsOwnDay(bool hasOwner, bool hasDay)
    {
        // Act
        var result = await _validator.TestValidateAsync(
            Command(hasOwner ? Guid.NewGuid() : null, hasDay ? _start : null), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_RefusesAnOwnerStartDate_WithNoOwner()
    {
        // Act
        var result = await _validator.TestValidateAsync(Command(null, _start), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.OwnerStartsOn);
    }

    [Fact]
    public async Task Validate_RefusesTheEmptyOwnerId()
    {
        // Act
        var result = await _validator.TestValidateAsync(Command(Guid.Empty, null), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.OwnerOrganizationId);
    }
}
