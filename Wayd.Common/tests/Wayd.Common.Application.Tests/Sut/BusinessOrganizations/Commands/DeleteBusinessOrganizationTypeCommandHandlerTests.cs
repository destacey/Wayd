using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class DeleteBusinessOrganizationTypeCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly DeleteBusinessOrganizationTypeCommandHandler _handler;

    public DeleteBusinessOrganizationTypeCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_DeletesATypeNothingHas()
    {
        // Arrange
        var type = _harness.AddType("Division");

        // Act
        var result = await _handler.Handle(new DeleteBusinessOrganizationTypeCommand(type.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _harness.DbContext.BusinessOrganizationTypes.Should().BeEmpty();
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_RefusesATypeAnOrganizationHas()
    {
        // Arrange
        var type = _harness.AddType("Division");
        _harness.Emea.UpdateDetails("EMEA", _harness.Emea.Code, null, type.Id, Wayd.Common.Domain.Events.EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var result = await _handler.Handle(new DeleteBusinessOrganizationTypeCommand(type.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.TypeInUse);
        _harness.DbContext.BusinessOrganizationTypes.Should().ContainSingle();
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ReportsATypeThatDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(new DeleteBusinessOrganizationTypeCommand(Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.NotFound);
    }
}
