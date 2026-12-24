using AwesomeAssertions;
using FluentValidation.TestHelper;
using NodaTime;
using Wayd.Web.Api.Models.Organizations.Teams;

namespace Wayd.Web.Api.Tests.Sut.Models.Organizations.Teams;

/// <summary>A team CSV row's owner columns, and what they become.</summary>
public sealed class ImportTeamRequestTests
{
    private readonly ImportTeamRequestValidator _validator = new();

    private static ImportTeamRequest Row(string? ownerCode, DateOnly? ownerStartsOn = null) =>
        new()
        {
            ImportId = "1",
            Type = "Team",
            Name = "Payments",
            Code = "PAY",
            ActiveDate = new DateOnly(2026, 1, 1),
            OwnerOrganizationCode = ownerCode,
            OwnerStartsOn = ownerStartsOn,
        };

    [Fact]
    public void ToImportTeamDto_CarriesTheOwner_Trimmed_AndItsFirstDay()
    {
        // Act
        var dto = Row(" EMEA ", new DateOnly(2026, 5, 1)).ToImportTeamDto();

        // Assert
        dto.OwnerOrganizationCode.Should().Be("EMEA");
        dto.OwnerStartsOn.Should().Be(new LocalDate(2026, 5, 1));
        dto.ActiveDate.Should().Be(new LocalDate(2026, 1, 1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ToImportTeamDto_ReadsABlankCodeAsNoOwner(string? ownerCode)
    {
        // Act
        var dto = Row(ownerCode).ToImportTeamDto();

        // Assert
        dto.OwnerOrganizationCode.Should().BeNull();
        dto.OwnerStartsOn.Should().BeNull();
    }

    [Fact]
    public void Validate_AcceptsAnOwnerWithItsFirstDay()
    {
        // Act
        var result = _validator.TestValidate(Row("EMEA", new DateOnly(2026, 5, 1)));

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Validate_RefusesAFirstDay_WithNoOwner(string? ownerCode)
    {
        // Act
        var result = _validator.TestValidate(Row(ownerCode, new DateOnly(2026, 5, 1)));

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.OwnerStartsOn)
            .WithErrorMessage("An OwnerStartsOn needs an OwnerOrganizationCode.");
    }
}
