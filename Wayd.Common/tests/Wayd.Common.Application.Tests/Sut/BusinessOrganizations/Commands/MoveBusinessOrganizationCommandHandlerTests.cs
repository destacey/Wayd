using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Tests.Shared.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class MoveBusinessOrganizationCommandHandlerTests
{
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly MoveBusinessOrganizationCommandHandler _handler;

    public MoveBusinessOrganizationCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_MovesItFromTheDay()
    {
        // Act
        var result = await _handler.Handle(new MoveBusinessOrganizationCommand(_harness.Sales.Id, _harness.Apac.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _harness.Sales.ParentPeriodOn(_october)!.ParentId.Should().Be(_harness.Apac.Id);
        _harness.Sales.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationMovedEvent>()
            .Which.Timestamp.Should().Be(_harness.DateTimeProvider.Now);
        _harness.DbContext.ReadBeforeTreeChange.Should().BeFalse("the tree must be read under its lock");
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenTheMoveIsRefusedOrTheOrganizationIsMissing()
    {
        // Act
        var loop = await _handler.Handle(new MoveBusinessOrganizationCommand(_harness.Emea.Id, _harness.Sales.Id, _october), TestContext.Current.CancellationToken);
        var missing = await _handler.Handle(new MoveBusinessOrganizationCommand(Guid.NewGuid(), _harness.Apac.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        loop.Error.Should().Contain("cannot be its parent");
        missing.Error.Should().Be(BusinessOrganizationErrors.NotFound);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ReportsACollisionAsAConflict_AndCommitsNothing()
    {
        // Arrange
        _harness.DbContext.NextSaveThrows = SaveFailures.UniqueKey();

        // Act
        var result = await _handler.Handle(new MoveBusinessOrganizationCommand(_harness.Sales.Id, _harness.Apac.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.Conflict);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ThrowsAnyOtherFailedSave()
    {
        // Arrange
        _harness.DbContext.NextSaveThrows = SaveFailures.Truncation();

        // Act
        var act = () => _handler.Handle(new MoveBusinessOrganizationCommand(_harness.Sales.Id, _harness.Apac.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<Microsoft.EntityFrameworkCore.DbUpdateException>();
    }
}
