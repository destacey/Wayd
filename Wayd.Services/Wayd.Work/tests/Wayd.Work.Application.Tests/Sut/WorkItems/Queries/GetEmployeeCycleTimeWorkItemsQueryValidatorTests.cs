using AwesomeAssertions;
using NodaTime;
using Wayd.Work.Application.WorkItems.Queries;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkItems.Queries;

public sealed class GetEmployeeCycleTimeWorkItemsQueryValidatorTests
{
    private readonly GetEmployeeCycleTimeWorkItemsQueryValidator _validator = new();

    [Fact]
    public void Validate_ASingleDay_IsValid()
    {
        // Arrange
        var day = new LocalDate(2026, 9, 1);
        var query = new GetEmployeeCycleTimeWorkItemsQuery(Guid.NewGuid(), day, day);

        // Act
        var result = _validator.Validate(query);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_NeitherDate_IsValid()
    {
        // Act
        var result = _validator.Validate(new GetEmployeeCycleTimeWorkItemsQuery(Guid.NewGuid()));

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_OnlyOneDate_IsInvalid()
    {
        // Arrange
        var query = new GetEmployeeCycleTimeWorkItemsQuery(Guid.NewGuid(), To: new LocalDate(2026, 9, 1));

        // Act
        var result = _validator.Validate(query);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.ErrorMessage == "Give both from and to dates, or neither for the default range.");
    }

    [Fact]
    public void Validate_EndBeforeStart_IsInvalid()
    {
        // Arrange
        var query = new GetEmployeeCycleTimeWorkItemsQuery(Guid.NewGuid(), new LocalDate(2026, 9, 2), new LocalDate(2026, 9, 1));

        // Act
        var result = _validator.Validate(query);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.ErrorMessage == "The end date must not be before the start date.");
    }
}
