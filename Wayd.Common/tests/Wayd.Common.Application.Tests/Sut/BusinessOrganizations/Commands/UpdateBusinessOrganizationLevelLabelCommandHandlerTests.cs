using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class UpdateBusinessOrganizationLevelLabelCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly UpdateBusinessOrganizationLevelLabelCommandHandler _handler;

    public UpdateBusinessOrganizationLevelLabelCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_KeepsItsOwnName_ButRefusesAnothers()
    {
        // Arrange
        var division = _harness.AddLabel("Division");
        _harness.AddLabel("Department");

        // Act
        var own = await _handler.Handle(new UpdateBusinessOrganizationLevelLabelCommand(division.Id, "Division", "Below the company"), TestContext.Current.CancellationToken);
        var anothers = await _handler.Handle(new UpdateBusinessOrganizationLevelLabelCommand(division.Id, "Department", null), TestContext.Current.CancellationToken);

        // Assert
        own.IsSuccess.Should().BeTrue();
        anothers.Error.Should().Be(BusinessOrganizationErrors.DuplicateLabelName);
        (division.Name, division.Description).Should().Be(("Division", "Below the company"));
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ReportsALabelThatDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(new UpdateBusinessOrganizationLevelLabelCommand(Guid.NewGuid(), "Division", null), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.NotFound);
    }
}
