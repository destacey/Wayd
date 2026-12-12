using AwesomeAssertions;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Work.Application.WorkItems.Queries;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkItems.Queries;

public sealed class SearchWorkItemsQueryValidatorTests
{
    private readonly SearchWorkItemsQueryValidator _validator = new();

    [Theory]
    [InlineData("a", 1)]
    [InlineData("search", PageSizes.Max)]
    public void Validate_TermAndTopWithinBounds_IsValid(string term, int top)
    {
        // Act
        var result = _validator.Validate(new SearchWorkItemsQuery(term, top, WorkTypeTier.Portfolio));

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_BlankTerm_IsInvalid(string term)
    {
        // Act
        var result = _validator.Validate(new SearchWorkItemsQuery(term, 50));

        // Assert
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(SearchWorkItemsQuery.SearchTerm));
    }

    [Fact]
    public void Validate_TermAtTheMaximumLength_IsValid()
    {
        // Act
        var result = _validator.Validate(new SearchWorkItemsQuery(new string('a', 256), 50));

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(WorkTypeTier.Other)]
    [InlineData(WorkTypeTier.Portfolio)]
    [InlineData(WorkTypeTier.Requirement)]
    [InlineData(WorkTypeTier.Task)]
    public void Validate_NoTierOrADefinedTier_IsValid(WorkTypeTier? tier)
    {
        // Act
        var result = _validator.Validate(new SearchWorkItemsQuery("search", 50, tier));

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_TermTooLong_IsInvalid()
    {
        // Act
        var result = _validator.Validate(new SearchWorkItemsQuery(new string('a', 257), 50));

        // Assert
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(SearchWorkItemsQuery.SearchTerm));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(PageSizes.Max + 1)]
    public void Validate_TopOutOfRange_IsInvalid(int top)
    {
        // Act
        var result = _validator.Validate(new SearchWorkItemsQuery("search", top));

        // Assert
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(SearchWorkItemsQuery.Top));
    }

    [Fact]
    public void Validate_UndefinedTier_IsInvalid()
    {
        // Act
        var result = _validator.Validate(new SearchWorkItemsQuery("search", 50, (WorkTypeTier)999));

        // Assert
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(SearchWorkItemsQuery.Tier));
    }
}
