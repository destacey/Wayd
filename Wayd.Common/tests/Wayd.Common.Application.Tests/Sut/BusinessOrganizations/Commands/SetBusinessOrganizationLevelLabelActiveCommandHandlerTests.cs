using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class SetBusinessOrganizationLevelLabelActiveCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly SetBusinessOrganizationLevelLabelActiveCommandHandler _handler;

    public SetBusinessOrganizationLevelLabelActiveCommandHandlerTests() => _handler = new(_harness.Scope);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_SetsWhetherTheLabelIsOffered_AndRefusesARepeat(bool isActive)
    {
        // Arrange
        var label = _harness.AddLabel("Division", isActive: !isActive);
        var command = new SetBusinessOrganizationLevelLabelActiveCommand(label.Id, isActive);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);
        var again = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        again.IsFailure.Should().BeTrue();
        label.IsActive.Should().Be(isActive);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ReportsALabelThatDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(new SetBusinessOrganizationLevelLabelActiveCommand(Guid.NewGuid(), true), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.NotFound);
    }
}
