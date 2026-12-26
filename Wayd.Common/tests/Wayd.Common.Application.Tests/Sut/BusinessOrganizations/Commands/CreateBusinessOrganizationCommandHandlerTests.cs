using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events.BusinessOrganizations;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class CreateBusinessOrganizationCommandHandlerTests
{
    private static readonly LocalDate _startsOn = new(2026, 9, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly CreateBusinessOrganizationCommandHandler _handler;

    public CreateBusinessOrganizationCommandHandlerTests() => _handler = new(_harness.Scope);

    private CreateBusinessOrganizationCommand Command(string code = "MKTG", Guid? typeId = null, Guid? parentId = null) =>
        new("Marketing", code, "Tells people", typeId, parentId ?? _harness.Emea.Id, _startsOn);

    [Fact]
    public async Task Handle_SavesItBeneathItsParent()
    {
        // Arrange
        var type = _harness.AddType("Department");

        // Act
        var result = await _handler.Handle(Command("mktg", type.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var created = _harness.DbContext.BusinessOrganizations.Single(o => o.Id == result.Value.Id);
        created.Code.Value.Should().Be("MKTG");
        created.TypeId.Should().Be(type.Id);
        var period = created.ParentPeriods.Should().ContainSingle().Which;
        (period.ParentId, period.DateRange.Start, period.DateRange.End).Should().Be((_harness.Emea.Id, _startsOn, null));
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_RefusesACodeAnyOrganizationHas_InEitherCase()
    {
        // Arrange
        _harness.Add("OLD", end: new LocalDate(2026, 2, 1));

        // Act
        var active = await _handler.Handle(Command("sales"), TestContext.Current.CancellationToken);
        var ended = await _handler.Handle(Command("OLD"), TestContext.Current.CancellationToken);

        // Assert
        active.Error.Should().Be(BusinessOrganizationErrors.DuplicateCode);
        ended.Error.Should().Be(BusinessOrganizationErrors.DuplicateCode);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_RefusesATypeThatIsInactiveOrUnknown()
    {
        // Arrange
        var inactive = _harness.AddType("Unit", isActive: false);

        // Act
        var retired = await _handler.Handle(Command(typeId: inactive.Id), TestContext.Current.CancellationToken);
        var unknown = await _handler.Handle(Command(typeId: Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        retired.Error.Should().Be(BusinessOrganizationErrors.TypeInactive);
        unknown.Error.Should().Be(BusinessOrganizationErrors.TypeNotFound);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenTheTreeRefusesIt()
    {
        // Act
        var result = await _handler.Handle(Command(parentId: Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be("The parent organization was not found.");
        _harness.DbContext.BusinessOrganizations.Count().Should().Be(4);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }

    [Theory]
    [InlineData("", "MKTG", false)]
    [InlineData("Marketing", "M", false)]
    [InlineData("Marketing", "mktg", true)]
    public void Validator_ChecksTheNameAndCode(string name, string code, bool valid)
    {
        // Arrange
        var command = new CreateBusinessOrganizationCommand(name, code, null, null, Guid.NewGuid(), _startsOn);

        // Act
        var result = new CreateBusinessOrganizationCommandValidator().Validate(command);

        // Assert
        result.IsValid.Should().Be(valid);
    }
}
