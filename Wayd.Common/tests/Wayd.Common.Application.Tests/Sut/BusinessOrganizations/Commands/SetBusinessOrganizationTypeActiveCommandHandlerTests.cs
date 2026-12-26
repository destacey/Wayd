using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class SetBusinessOrganizationTypeActiveCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly SetBusinessOrganizationTypeActiveCommandHandler _handler;

    public SetBusinessOrganizationTypeActiveCommandHandlerTests() => _handler = new(_harness.Scope);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_SetsWhetherTheTypeIsOffered_AndRefusesARepeat(bool isActive)
    {
        // Arrange
        var type = _harness.AddType("Division", isActive: !isActive);
        var command = new SetBusinessOrganizationTypeActiveCommand(type.Id, isActive);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);
        var again = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        again.IsFailure.Should().BeTrue();
        type.IsActive.Should().Be(isActive);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ReportsATypeThatDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(new SetBusinessOrganizationTypeActiveCommand(Guid.NewGuid(), true), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.NotFound);
    }
}
