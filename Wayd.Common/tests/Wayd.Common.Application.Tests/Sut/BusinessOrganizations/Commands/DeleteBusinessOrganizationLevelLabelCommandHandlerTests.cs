using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class DeleteBusinessOrganizationLevelLabelCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly DeleteBusinessOrganizationLevelLabelCommandHandler _handler;

    public DeleteBusinessOrganizationLevelLabelCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_DeletesALabelNothingHas()
    {
        // Arrange
        var label = _harness.AddLabel("Division");

        // Act
        var result = await _handler.Handle(new DeleteBusinessOrganizationLevelLabelCommand(label.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _harness.DbContext.BusinessOrganizationLevelLabels.Should().BeEmpty();
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_RefusesALabelAnOrganizationHas()
    {
        // Arrange
        var label = _harness.AddLabel("Division");
        _harness.Emea.UpdateDetails("EMEA", _harness.Emea.Code, null, label.Id, Wayd.Common.Domain.Events.EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var result = await _handler.Handle(new DeleteBusinessOrganizationLevelLabelCommand(label.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.LabelInUse);
        _harness.DbContext.BusinessOrganizationLevelLabels.Should().ContainSingle();
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ReportsALabelThatDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(new DeleteBusinessOrganizationLevelLabelCommand(Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.NotFound);
    }
}
