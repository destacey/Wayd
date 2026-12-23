using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class DeleteBusinessOrganizationCommandHandlerTests
{
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly DeleteBusinessOrganizationCommandHandler _handler;

    public DeleteBusinessOrganizationCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_RemovesIt()
    {
        // Arrange
        var planned = _harness.Add("NEXT", start: _october);

        // Act
        var result = await _handler.Handle(new DeleteBusinessOrganizationCommand(planned.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _harness.DbContext.BusinessOrganizations.Should().NotContain(planned);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenItIsRefused()
    {
        // Act
        var result = await _handler.Handle(new DeleteBusinessOrganizationCommand(_harness.Emea.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Contain("End it instead");
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }
}
