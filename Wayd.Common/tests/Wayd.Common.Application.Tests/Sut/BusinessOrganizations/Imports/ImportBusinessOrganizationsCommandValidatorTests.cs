using FluentValidation.TestHelper;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Imports;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Imports;

public sealed class ImportBusinessOrganizationsCommandValidatorTests
{
    private static readonly ImportBusinessOrganizationDto _valid = new("EMEA", "EMEA", null, null, null, new LocalDate(2026, 1, 1), null);

    private readonly ImportBusinessOrganizationDtoValidator _validator = new();

    [Fact]
    public void Validate_AcceptsARowWithOnlyWhatIsRequired()
    {
        // Arrange & Act
        var result = _validator.TestValidate(_valid);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_RefusesAShapeNoOrganizationCanHave()
    {
        // Arrange
        var row = _valid with { Code = "E-1", Name = "", ParentCode = "", LevelLabel = new string('x', 65), EndsOn = new LocalDate(2025, 12, 31) };

        // Act
        var result = _validator.TestValidate(row);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Code);
        result.ShouldHaveValidationErrorFor(r => r.Name);
        result.ShouldHaveValidationErrorFor(r => r.ParentCode);
        result.ShouldHaveValidationErrorFor(r => r.LevelLabel);
        result.ShouldHaveValidationErrorFor(r => r.EndsOn);
    }

    [Fact]
    public void Validate_RefusesAnEmptyFile()
    {
        // Arrange & Act
        var result = new ImportBusinessOrganizationsCommandValidator().TestValidate(new ImportBusinessOrganizationsCommand([]));

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Rows);
    }
}
