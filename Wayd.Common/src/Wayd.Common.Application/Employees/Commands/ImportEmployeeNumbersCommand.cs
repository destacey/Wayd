using CSharpFunctionalExtensions;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Application.Employees.Imports;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Imports.Commands;
using Wayd.Common.Application.Interfaces;

namespace Wayd.Common.Application.Employees.Commands;

/// <summary>
/// Submits a file of employee number changes to import, and answers with the id of the run.
/// </summary>
/// <remarks>
/// The application boundary for this import: a controller parses the file and checks each row's shape, then
/// hands the parsed rows here, where the definition that applies them is found and each payload stored.
/// </remarks>
public sealed record ImportEmployeeNumbersCommand(
    IReadOnlyList<SubmittedImportRow<ImportEmployeeNumberChangeDto>> Rows,
    Guid? SubmissionGroupId = null,
    bool ValidateOnly = false) : ICommand<Guid>;

/// <summary>
/// Validates the rows themselves, on the handler pipeline, so the check holds for any caller rather than only
/// the endpoint that validates its request model first.
/// </summary>
public sealed class ImportEmployeeNumbersCommandValidator : CustomValidator<ImportEmployeeNumbersCommand>
{
    public ImportEmployeeNumbersCommandValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(c => c.Rows)
            .NotEmpty();

        RuleForEach(c => c.Rows)
            .ChildRules(row => row.RuleFor(r => r.Data).NotNull().SetValidator(new ImportEmployeeNumberChangeDtoValidator()));
    }
}

public sealed class ImportEmployeeNumbersCommandHandler(
    IImportDefinitionRegistry registry,
    IDispatcher dispatcher) : ICommandHandler<ImportEmployeeNumbersCommand, Guid>
{
    private readonly IImportDefinitionRegistry _registry = registry;
    private readonly IDispatcher _dispatcher = dispatcher;

    public async Task<Result<Guid>> Handle(ImportEmployeeNumbersCommand command, CancellationToken cancellationToken)
    {
        if (command.Rows.Count == 0)
            return Result.Failure<Guid>("The file contains no employee number changes.");

        var definition = _registry.Find(EmployeeNumberImportDefinition.ImportKey);
        if (definition.IsFailure)
            return Result.Failure<Guid>(definition.Error);

        var rows = command.Rows
            .Select(r => new SubmittedImportRow(r.ImportId, definition.Value.SerializeRow(r.Data)))
            .ToList();

        return await _dispatcher.Send(
            new SubmitImportCommand(EmployeeNumberImportDefinition.ImportKey, rows, command.SubmissionGroupId, command.ValidateOnly),
            cancellationToken);
    }
}
