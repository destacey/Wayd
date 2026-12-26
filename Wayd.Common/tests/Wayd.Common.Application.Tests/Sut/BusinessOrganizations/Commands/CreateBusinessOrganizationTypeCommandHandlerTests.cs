using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class CreateBusinessOrganizationTypeCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly CreateBusinessOrganizationTypeCommandHandler _handler;

    public CreateBusinessOrganizationTypeCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_NumbersTheFirstTypeOne()
    {
        // Act
        var result = await _handler.Handle(new CreateBusinessOrganizationTypeCommand("Division", null), TestContext.Current.CancellationToken);

        // Assert
        _harness.DbContext.BusinessOrganizationTypes.Single(l => l.Id == result.Value).Order.Should().Be(1);
    }

    [Fact]
    public async Task Handle_AddsTheTypeLast()
    {
        // Arrange
        _harness.AddType("Division");
        _harness.AddType("Department");

        // Act
        var result = await _handler.Handle(new CreateBusinessOrganizationTypeCommand(" Group ", null), TestContext.Current.CancellationToken);

        // Assert
        var created = _harness.DbContext.BusinessOrganizationTypes.Single(l => l.Id == result.Value);
        (created.Name, created.Order).Should().Be(("Group", 3));
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_RefusesANameAnotherTypeHas()
    {
        // Arrange
        _harness.AddType("Division", isActive: false);

        // Act
        var result = await _handler.Handle(new CreateBusinessOrganizationTypeCommand("Division ", null), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.DuplicateTypeName);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }
}
