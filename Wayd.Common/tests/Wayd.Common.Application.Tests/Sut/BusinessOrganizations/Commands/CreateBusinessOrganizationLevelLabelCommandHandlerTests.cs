using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class CreateBusinessOrganizationLevelLabelCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly CreateBusinessOrganizationLevelLabelCommandHandler _handler;

    public CreateBusinessOrganizationLevelLabelCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_AddsTheLabelLast()
    {
        // Arrange
        _harness.AddLabel("Division");
        _harness.AddLabel("Department");

        // Act
        var result = await _handler.Handle(new CreateBusinessOrganizationLevelLabelCommand(" Group ", null), TestContext.Current.CancellationToken);

        // Assert
        var created = _harness.DbContext.BusinessOrganizationLevelLabels.Single(l => l.Id == result.Value);
        (created.Name, created.Order).Should().Be(("Group", 2));
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_RefusesANameAnotherLabelHas()
    {
        // Arrange
        _harness.AddLabel("Division", isActive: false);

        // Act
        var result = await _handler.Handle(new CreateBusinessOrganizationLevelLabelCommand("Division ", null), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.DuplicateLabelName);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }
}
