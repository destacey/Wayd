using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events.BusinessOrganizations;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class UpdateBusinessOrganizationCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly UpdateBusinessOrganizationCommandHandler _handler;

    public UpdateBusinessOrganizationCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_ChangesTheDetails()
    {
        // Act
        var result = await _handler.Handle(new UpdateBusinessOrganizationCommand(_harness.Sales.Id, "Global Sales", "gsales", null, null), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        (_harness.Sales.Name, _harness.Sales.Code.Value).Should().Be(("Global Sales", "GSALES"));
        _harness.Sales.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationDetailsUpdatedEvent>()
            .Which.Actor.UserId.Should().Be("user-1");
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_KeepsItsOwnCode_ButRefusesAnothers()
    {
        // Act
        var own = await _handler.Handle(new UpdateBusinessOrganizationCommand(_harness.Sales.Id, "Selling", "SALES", null, null), TestContext.Current.CancellationToken);
        var anothers = await _handler.Handle(new UpdateBusinessOrganizationCommand(_harness.Sales.Id, "Selling", "emea", null, null), TestContext.Current.CancellationToken);

        // Assert
        own.IsSuccess.Should().BeTrue();
        anothers.Error.Should().Be(BusinessOrganizationErrors.DuplicateCode);
    }

    [Fact]
    public async Task Handle_KeepsAnInactiveLabelItHas_ButCannotBeGivenOne()
    {
        // Arrange
        var label = _harness.AddLabel("Department");
        await _handler.Handle(new UpdateBusinessOrganizationCommand(_harness.Sales.Id, "Sales", "SALES", null, label.Id), TestContext.Current.CancellationToken);
        label.Deactivate(Wayd.Common.Domain.Events.EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var keeps = await _handler.Handle(new UpdateBusinessOrganizationCommand(_harness.Sales.Id, "Selling", "SALES", null, label.Id), TestContext.Current.CancellationToken);
        var given = await _handler.Handle(new UpdateBusinessOrganizationCommand(_harness.Emea.Id, "EMEA", "EMEA", null, label.Id), TestContext.Current.CancellationToken);

        // Assert
        keeps.IsSuccess.Should().BeTrue();
        given.Error.Should().Be(BusinessOrganizationErrors.LabelInactive);
        _harness.Emea.LevelLabelId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ReportsAnOrganizationThatDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(new UpdateBusinessOrganizationCommand(Guid.NewGuid(), "Sales", "NEW", null, null), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.NotFound);
    }

    [Fact]
    public async Task Handle_ReportsAnEditMadeAtTheSameMomentAsAConflict()
    {
        // Arrange
        _harness.DbContext.NextSaveThrows = new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException();

        // Act
        var result = await _handler.Handle(new UpdateBusinessOrganizationCommand(_harness.Sales.Id, "Selling", "SALES", null, null), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.Conflict);
    }
}
