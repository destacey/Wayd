using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events.BusinessOrganizations;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Ownership.Commands;

public sealed class ChangeRecordOwnerCommandHandlerTests
{
    private static readonly LocalDate _july = new(2026, 7, 1);
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly OwnershipTestHarness _harness = new();
    private readonly ChangeRecordOwnerCommandHandler _handler;
    private readonly Guid _crew = Guid.NewGuid();

    public ChangeRecordOwnerCommandHandlerTests() => _handler = new(_harness.Scope);

    private Task<CSharpFunctionalExtensions.Result> Change(Guid organizationId, LocalDate effectiveOn) =>
        _handler.Handle(new ChangeRecordOwnerCommand(OwnershipTestHarness.Crew.Key, _crew, organizationId, effectiveOn), TestContext.Current.CancellationToken);

    private void ShouldHaveSaved(int times)
    {
        _harness.Organizations.DbContext.SaveChangesCallCount.Should().Be(times);
        _harness.Organizations.DbContext.CommitCallCount.Should().Be(times);
    }

    [Fact]
    public async Task Handle_SetsTheFirstOwner_ThenChangesIt()
    {
        // Arrange
        var (emea, apac) = (_harness.Organizations.Emea, _harness.Organizations.Apac);

        // Act
        var first = await Change(emea.Id, _july);
        var second = await Change(apac.Id, _october);

        // Assert
        (first.IsSuccess, second.IsSuccess).Should().Be((true, true));
        var ownership = _harness.Organizations.DbContext.RecordOwnerships.Should().ContainSingle().Which;
        ownership.Periods.Select(p => (p.OrganizationId, p.DateRange.Start)).Should().Equal((emea.Id, _july), (apac.Id, _october));
        ownership.DomainEvents.OfType<RecordOwnerChangedEvent>().Select(e => e.Actor.UserId).Should().Equal("user-1", "user-1");
        ShouldHaveSaved(2);
    }

    [Fact]
    public async Task Handle_PassesOnTheLastDay_ForAFirstOwnerAndALaterOne()
    {
        // Arrange
        var (root, emea, apac) = (_harness.Organizations.Root, _harness.Organizations.Emea, _harness.Organizations.Apac);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var first = await _handler.Handle(new ChangeRecordOwnerCommand(OwnershipTestHarness.Crew.Key, _crew, emea.Id, _july, _october.PlusDays(-1)), ct);
        var second = await _handler.Handle(new ChangeRecordOwnerCommand(OwnershipTestHarness.Crew.Key, _crew, apac.Id, _july.PlusDays(1), _july.PlusDays(2)), ct);

        // Assert
        (first.IsSuccess, second.IsSuccess).Should().Be((true, true));
        _harness.Organizations.DbContext.RecordOwnerships.Single().Periods.Select(p => (p.OrganizationId, p.DateRange.Start)).Should().Equal(
            (emea.Id, _july), (apac.Id, _july.PlusDays(1)), (emea.Id, _july.PlusDays(3)), (root.Id, _october));
    }

    [Fact]
    public void Validator_RefusesALastDayBeforeTheFirst()
    {
        // Arrange
        var validator = new ChangeRecordOwnerCommandValidator();
        ChangeRecordOwnerCommand Command(LocalDate? lastDay) => new(OwnershipTestHarness.Crew.Key, _crew, Guid.NewGuid(), _july, lastDay);

        // Act
        bool[] valid = [.. new LocalDate?[] { null, _july, _july.PlusDays(-1) }.Select(d => validator.Validate(Command(d)).IsValid)];

        // Assert
        valid.Should().Equal(true, true, false);
    }

    [Fact]
    public async Task Handle_IsRefused_OnADayTheRecordHasAParent_ButNotOnTheDayItLeaves()
    {
        // Arrange
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, Guid.NewGuid(), _july, _october.PlusDays(-1));

        // Act
        var beneath = await Change(_harness.Organizations.Emea.Id, _october.PlusDays(-1));
        var savedWhenRefused = _harness.Organizations.DbContext.SaveChangesCallCount;
        var leaving = await Change(_harness.Organizations.Emea.Id, _october);

        // Assert
        beneath.Error.Should().Be(RecordOwnershipErrors.HasParent);
        savedWhenRefused.Should().Be(0);
        leaving.IsSuccess.Should().BeTrue();
        ShouldHaveSaved(1);
    }

    [Theory]
    [InlineData(true, false, true, false, true)]
    [InlineData(false, true, true, false, true)]
    [InlineData(false, false, true, false, false)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, true, true, true, false)]
    public async Task Handle_NeedsToViewBusinessOrganizations_AndToChangeTheRecordOrManageThem(
        bool canUpdateRecord, bool canManage, bool canView, bool readOnlyToken, bool allowed)
    {
        // Arrange
        _harness.SetCanView(canView);
        _harness.Crews.Access = new("Crew One", canUpdateRecord);
        _harness.Principal.Setup(p => p.HasPermission("Permissions.BusinessOrganizations.Manage", It.IsAny<CancellationToken>())).ReturnsAsync(canManage);
        _harness.Principal.SetupGet(p => p.IsReadOnly).Returns(readOnlyToken);

        // Act
        var result = await Change(_harness.Organizations.Emea.Id, _july);

        // Assert
        result.IsSuccess.Should().Be(allowed);
        if (!allowed)
            RecordOwnershipErrors.IsForbidden(result.Error).Should().BeTrue();
        ShouldHaveSaved(allowed ? 1 : 0);
    }

    [Fact]
    public async Task Handle_ReportsARecordTheCallerCannotRead_AsNotFound_EvenToWhoeverManagesTheTree()
    {
        // Arrange
        _harness.Crews.Access = null;
        _harness.Principal.Setup(p => p.HasPermission(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var result = await Change(_harness.Organizations.Emea.Id, _july);

        // Assert
        result.Error.Should().Be(RecordOwnershipErrors.SubjectNotFound);
        RecordOwnershipErrors.IsNotFound(result.Error).Should().BeTrue();
        ShouldHaveSaved(0);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenTheTreeRefuses()
    {
        // Act
        var result = await Change(Guid.NewGuid(), _july);

        // Assert
        result.Error.Should().Contain("was not found");
        _harness.Organizations.DbContext.RecordOwnerships.Should().BeEmpty();
        ShouldHaveSaved(0);
    }

    [Fact]
    public async Task Handle_ReportsACollision_AsAConflict()
    {
        // Arrange
        _harness.Organizations.DbContext.NextSaveThrows = new DbUpdateConcurrencyException();

        // Act
        var result = await Change(_harness.Organizations.Emea.Id, _july);

        // Assert
        result.Error.Should().Be(BusinessOrganizationErrors.Conflict);
        _harness.Organizations.DbContext.CommitCallCount.Should().Be(0);
    }
}
