using FluentValidation.TestHelper;
using NodaTime;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Organization.Application.TeamsOfTeams.Commands;
using Wayd.Organization.Application.Tests.Infrastructure;

namespace Wayd.Organization.Application.Tests.Sut.TeamsOfTeams.Commands;

public sealed class CreateTeamOfTeamsCommandValidatorTests : IDisposable
{
    private static readonly LocalDate _start = new(2026, 2, 1);

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly CreateTeamOfTeamsCommandValidator _validator;

    public CreateTeamOfTeamsCommandValidatorTests() => _validator = new(_dbContext);

    public void Dispose() => _dbContext.Dispose();

    private static CreateTeamOfTeamsCommand Command(Guid? ownerId, LocalDate? ownerStartsOn) =>
        new("Payments ART", new TeamCode("ART"), null, _start, ownerId, ownerStartsOn);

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
