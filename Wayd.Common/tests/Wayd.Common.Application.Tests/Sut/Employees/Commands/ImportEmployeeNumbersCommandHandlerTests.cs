using AwesomeAssertions;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Employees.Commands;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Application.Employees.Imports;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Imports.Commands;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Models;
using Wayd.Tests.Shared;

namespace Wayd.Common.Application.Tests.Sut.Employees.Commands;

public sealed class ImportEmployeeNumbersCommandHandlerTests
{
    private readonly FakeWaydDbContext _dbContext = new();
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly EmployeeNumberImportDefinition _definition;

    public ImportEmployeeNumbersCommandHandlerTests()
    {
        var clock = new TestingDateTimeProvider(new FakeClock(Instant.FromUtc(2026, 12, 5, 0, 0)));
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(SystemUser.Id);
        _definition = new EmployeeNumberImportDefinition(_dbContext, clock, currentUser.Object, new ImportPayloadSerializer());

        _dispatcher
            .Setup(d => d.Send(It.IsAny<SubmitImportCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CSharpFunctionalExtensions.Result.Success(Guid.CreateVersion7()));
    }

    private ImportEmployeeNumbersCommandHandler CreateHandler() =>
        new(new ImportDefinitionRegistry([_definition]), _dispatcher.Object);

    private static SubmittedImportRow<ImportEmployeeNumberChangeDto> Row(
        string importId = "r1",
        string? currentNumber = "GEN-0001",
        string? email = null,
        string newNumber = "E-4471") =>
        new(importId, new ImportEmployeeNumberChangeDto(currentNumber, email is null ? null : new EmailAddress(email), newNumber));

    [Fact]
    public async Task Handle_SubmitsEachRowAgainstTheEmployeeNumberImport()
    {
        // Arrange
        SubmitImportCommand? captured = null;
        _dispatcher
            .Setup(d => d.Send(It.IsAny<SubmitImportCommand>(), It.IsAny<CancellationToken>()))
            .Callback((ICommand<Guid> c, CancellationToken _) => captured = (SubmitImportCommand)c)
            .ReturnsAsync(CSharpFunctionalExtensions.Result.Success(Guid.CreateVersion7()));

        // Act
        var result = await CreateHandler().Handle(
            new ImportEmployeeNumbersCommand([Row("r1"), Row("r2", newNumber: "E-4472")], ValidateOnly: true),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured!.ImportType.Should().Be(EmployeeNumberImportDefinition.ImportKey);
        captured.ValidateOnly.Should().BeTrue();
        captured.Rows.Select(r => r.ImportId).Should().Equal("r1", "r2");
        captured.Rows.Last().Payload.Should().Contain("E-4472");
    }

    [Fact]
    public async Task Handle_ForAnEmptyFile_FailsWithoutSubmitting()
    {
        // Arrange & Act
        var result = await CreateHandler().Handle(new ImportEmployeeNumbersCommand([]), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public void Validator_RejectsARowThatNamesNeitherANumberNorAnEmail()
    {
        // Arrange
        var row = Row(currentNumber: null, email: null);

        // Act
        var result = new ImportEmployeeNumbersCommandValidator().Validate(new ImportEmployeeNumbersCommand([row]));

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validator_RejectsANewNumberLongerThanASyncCanHold()
    {
        // Arrange
        var row = Row(newNumber: new string('9', 65));

        // Act
        var result = new ImportEmployeeNumbersCommandValidator().Validate(new ImportEmployeeNumbersCommand([row]));

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("GEN-0001", null)]
    [InlineData(null, "avery.chen@acme.example")]
    [InlineData("GEN-0001", "avery.chen@acme.example")]
    public void Validator_AcceptsARowFoundByNumberEmailOrBoth(string? currentNumber, string? email)
    {
        // Arrange & Act
        var result = new ImportEmployeeNumbersCommandValidator().Validate(
            new ImportEmployeeNumbersCommand([Row(currentNumber: currentNumber, email: email)]));

        // Assert
        result.IsValid.Should().BeTrue();
    }
}
