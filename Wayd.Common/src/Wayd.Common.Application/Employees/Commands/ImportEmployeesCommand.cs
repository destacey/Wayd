using CSharpFunctionalExtensions;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Application.Employees.Imports;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Imports.Commands;
using Wayd.Common.Application.Interfaces;

namespace Wayd.Common.Application.Employees.Commands;

/// <summary>
/// Submits a file of employees to import, and answers with the id of the run.
/// </summary>
/// <remarks>
/// The application boundary for this import. A controller parses the file, checks the permission and
/// validates each row's shape, then hands the parsed rows here; which definition applies them and how a
/// payload is stored belong on this side. A rule about the whole file, or an authorization question the
/// permission claim alone cannot answer, goes in this handler.
/// </remarks>
public sealed record ImportEmployeesCommand(IReadOnlyList<SubmittedImportRow<ImportEmployeeDto>> Rows, Guid? SubmissionGroupId = null, bool ValidateOnly = false) : ICommand<Guid>;

/// <summary>
/// Validates the rows themselves, not the file they arrived in.
/// </summary>
/// <remarks>
/// On the handler pipeline, so the check holds for any caller, not only an endpoint that validates its
/// request model first.
/// </remarks>
public sealed class ImportEmployeesCommandValidator : CustomValidator<ImportEmployeesCommand>
{
    public ImportEmployeesCommandValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(c => c.Rows)
            .NotEmpty();

        RuleForEach(c => c.Rows)
            .ChildRules(row => row.RuleFor(r => r.Data).NotNull().SetValidator(new ImportEmployeeDtoValidator()));
    }
}

public sealed class ImportEmployeesCommandHandler(
    IImportDefinitionRegistry registry,
    IDispatcher dispatcher) : ICommandHandler<ImportEmployeesCommand, Guid>
{
    private readonly IImportDefinitionRegistry _registry = registry;
    private readonly IDispatcher _dispatcher = dispatcher;

    public async Task<Result<Guid>> Handle(ImportEmployeesCommand command, CancellationToken cancellationToken)
    {
        if (command.Rows.Count == 0)
            return Result.Failure<Guid>("The file contains no employees.");

        var definition = _registry.Find(EmployeeImportDefinition.ImportKey);
        if (definition.IsFailure)
            return Result.Failure<Guid>(definition.Error);

        // The definition owns how a row is stored, so the same payload shape reaches the runner whether it
        // applies now or days later after a resume.
        var rows = command.Rows
            .Select(r => new SubmittedImportRow(r.ImportId, definition.Value.SerializeRow(r.Data)))
            .ToList();

        return await _dispatcher.Send(
            new SubmitImportCommand(EmployeeImportDefinition.ImportKey, rows, command.SubmissionGroupId, command.ValidateOnly), cancellationToken);
    }
}
