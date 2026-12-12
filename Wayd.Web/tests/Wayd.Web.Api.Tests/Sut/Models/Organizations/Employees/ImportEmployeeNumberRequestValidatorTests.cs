using AwesomeAssertions;
using FluentValidation.TestHelper;
using Wayd.Web.Api.Models.Organizations.Employees;

namespace Wayd.Web.Api.Tests.Sut.Models.Organizations.Employees;

public sealed class ImportEmployeeNumberRequestValidatorTests
{
    private readonly ImportEmployeeNumberRequestValidator _validator = new();

    [Theory]
    [InlineData("GEN-0001", null)]
    [InlineData(null, "avery.chen@acme.example")]
    [InlineData("GEN-0001", "avery.chen@acme.example")]
    public void Row_FoundByNumberEmailOrBoth_Passes(string? currentNumber, string? email)
    {
        // Arrange
        var request = new ImportEmployeeNumberRequest { CurrentEmployeeNumber = currentNumber, Email = email, NewEmployeeNumber = "E-4471" };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Row_WithNeitherNumberNorEmail_Fails()
    {
        // Arrange — blank cells, as a CSV row leaves them
        var request = new ImportEmployeeNumberRequest { CurrentEmployeeNumber = " ", Email = "", NewEmployeeNumber = "E-4471" };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.CurrentEmployeeNumber);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("spaces in@acme.example")]
    public void MalformedEmail_Fails(string email)
    {
        // Arrange — the cast to EmailAddress would otherwise throw, a 500 rather than a 422
        var request = new ImportEmployeeNumberRequest { Email = email, NewEmployeeNumber = "E-4471" };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Email);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankNewEmployeeNumber_Fails(string newNumber)
    {
        // Arrange
        var request = new ImportEmployeeNumberRequest { CurrentEmployeeNumber = "GEN-0001", NewEmployeeNumber = newNumber };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.NewEmployeeNumber);
    }

    [Fact]
    public void NewEmployeeNumber_LongerThanASyncCanHold_Fails()
    {
        // Arrange
        var request = new ImportEmployeeNumberRequest { CurrentEmployeeNumber = "GEN-0001", NewEmployeeNumber = new string('9', 65) };

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.NewEmployeeNumber);
    }

    [Fact]
    public void ToImportEmployeeNumberChangeDto_TrimsValues_AndLeavesBlankCellsNull()
    {
        // Arrange
        var request = new ImportEmployeeNumberRequest { CurrentEmployeeNumber = "  ", Email = " avery.chen@acme.example ", NewEmployeeNumber = " E-4471 " };

        // Act
        var dto = request.ToImportEmployeeNumberChangeDto();

        // Assert
        dto.CurrentEmployeeNumber.Should().BeNull();
        dto.Email!.Value.Should().Be("avery.chen@acme.example");
        dto.NewEmployeeNumber.Should().Be("E-4471");
    }
}
