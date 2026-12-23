using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Imports.Commands;

namespace Wayd.Common.Application.BusinessOrganizations.Imports;

/// <summary>Submits a file of business organizations to import, and answers with the id of the run.</summary>
/// <param name="Rows">The parsed rows, in any order.</param>
/// <param name="SubmissionGroupId">Groups the runs of files posted together.</param>
/// <param name="ValidateOnly">Checks every row and creates nothing.</param>
public sealed record ImportBusinessOrganizationsCommand(
    IReadOnlyList<SubmittedImportRow<ImportBusinessOrganizationDto>> Rows,
    Guid? SubmissionGroupId = null,
    bool ValidateOnly = false) : ICommand<Guid>;

public sealed class ImportBusinessOrganizationsCommandValidator : CustomValidator<ImportBusinessOrganizationsCommand>
{
    public ImportBusinessOrganizationsCommandValidator()
    {
        RuleFor(c => c.Rows).NotEmpty();
        RuleForEach(c => c.Rows)
            .ChildRules(row => row.RuleFor(r => r.Data).NotNull().SetValidator(new ImportBusinessOrganizationDtoValidator()));
    }
}

public sealed class ImportBusinessOrganizationsCommandHandler(IImportDefinitionRegistry registry, IDispatcher dispatcher)
    : ICommandHandler<ImportBusinessOrganizationsCommand, Guid>
{
    private readonly IImportDefinitionRegistry _registry = registry;
    private readonly IDispatcher _dispatcher = dispatcher;

    public async Task<Result<Guid>> Handle(ImportBusinessOrganizationsCommand command, CancellationToken cancellationToken)
    {
        if (command.Rows.Count == 0)
            return Result.Failure<Guid>("The file contains no business organizations.");

        var definition = _registry.Find(BusinessOrganizationImportDefinition.ImportKey);
        if (definition.IsFailure)
            return Result.Failure<Guid>(definition.Error);

        var rows = command.Rows
            .Select(r => new SubmittedImportRow(r.ImportId, definition.Value.SerializeRow(r.Data)))
            .ToList();

        return await _dispatcher.Send(
            new SubmitImportCommand(BusinessOrganizationImportDefinition.ImportKey, rows, command.SubmissionGroupId, command.ValidateOnly),
            cancellationToken);
    }
}
