using CsvHelper;
using Wayd.Common.Extensions;
using Wayd.ProjectPortfolioManagement.Application.Programs.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Enums;

namespace Wayd.Web.Api.Models.Ppm.Programs;

/// <summary>
/// A single CSV row for the program import. The owning portfolio is referenced by id and strategic themes
/// by a semicolon-separated list of ids; role columns hold semicolon-separated employee numbers.
/// <c>Status</c> is the status the program should end up in (case-insensitive), reached by replaying
/// the real lifecycle transitions.
/// </summary>
[CsvRecord]
public sealed partial class ImportProgramRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it. Leave a cell blank and the row is known by its position instead, but the
    /// column itself must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>The program's name. Required; at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the program is for. Required; at most 2048 characters.</summary>
    public string Description { get; set; } = default!;

    /// <summary>The owning portfolio, by id.</summary>
    public Guid PortfolioId { get; set; }

    /// <summary>The program's status.</summary>
    [CsvValues(typeof(ProgramStatus))]
    public string Status { get; set; } = nameof(ProgramStatus.Active);

    /// <summary>The first day the program plans to run.</summary>
    public DateOnly? Start { get; set; }

    /// <summary>On or after Start. Start and End are both empty or both set.</summary>
    public DateOnly? End { get; set; }

    /// <summary>
    /// The date the program was proposed. Required on every row, though not yet stored: a program keeps no
    /// transition dates beyond the audit stamp, which records when the file was uploaded.
    /// </summary>
    public DateOnly? CreatedOn { get; set; }

    /// <summary>
    /// The date the program became active. Required once the status is Active or Completed, optional on a
    /// canceled program, and rejected on one that never got that far. An import cannot complete or cancel a
    /// program, so the closing date belongs to the finalize import.
    /// </summary>
    public DateOnly? ActivatedOn { get; set; }

    /// <summary>Semicolon-separated strategic theme ids.</summary>
    public string? StrategicThemes { get; set; }
    /// <summary>Semicolon-separated employee numbers.</summary>
    public string? Sponsors { get; set; }

    /// <summary>Semicolon-separated employee numbers.</summary>
    public string? Owners { get; set; }

    /// <summary>Semicolon-separated employee numbers.</summary>
    public string? Managers { get; set; }

    /// <summary>
    /// Links to add to the program, separated by semicolons, each written Name|URL — for example
    /// <c>Charter|https://example.com/charter; Team wiki|https://example.com/wiki</c>. A name cannot contain | or ;,
    /// and a ; inside a URL is written %3B. Each URL must be a full http or https address. A malformed entry rejects
    /// the row.
    /// </summary>
    public string? Links { get; set; }

    public ImportProgramDto ToImportProgramDto()
    {
        var status = Enum.Parse<ProgramStatus>(Status.Trim(), ignoreCase: true);

        return new ImportProgramDto(
            Name,
            Description,
            status,
            PortfolioId,
            Start?.ToLocalDate(),
            End?.ToLocalDate(),
            // Required by the validator that runs before this mapping.
            CreatedOn!.Value.ToLocalDate(),
            ActivatedOn?.ToLocalDate(),
            CsvList.SplitIds(StrategicThemes),
            CsvList.Split(Sponsors),
            CsvList.Split(Owners),
            CsvList.Split(Managers),
            Links);
    }
}

public sealed class ImportProgramRequestValidator : CustomValidator<ImportProgramRequest>
{
    public ImportProgramRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(p => p.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(p => p.Description)
            .NotEmpty()
            .MaximumLength(2048);

        RuleFor(p => p.PortfolioId)
            .NotEmpty();

        RuleFor(p => p.StrategicThemes)
            .Must(CsvList.AreAllIds)
                .WithMessage("StrategicThemes must be a semicolon-separated list of ids.");

        RuleFor(p => p.Status)
            .NotEmpty()
            .Must(s => Enum.TryParse<ProgramStatus>(s.Trim(), ignoreCase: true, out _))
                .WithMessage("Status must be one of 'Proposed', 'Active', 'Completed' or 'Canceled'.");

        RuleFor(p => p)
            .Must(p => (p.Start is null && p.End is null) || (p.Start is not null && p.End is not null))
                .WithMessage("Start and End must either both be empty or both have a value.");

        RuleFor(p => p.End)
            .Must((p, end) => end is null || p.Start is null || p.Start <= end)
                .WithMessage("End date must be on or after the start date.");

        RuleFor(p => p.CreatedOn)
            .NotNull()
                .WithMessage("Every program must have a CreatedOn date.");

        // Which of the remaining two a row may carry depends on the status, which is parsed here rather
        // than compared as text so 'active' and 'Active' are the same row.
        When(p => StatusOf(p) is ProgramStatus.Active or ProgramStatus.Completed,
            () => RuleFor(p => p.ActivatedOn)
                .NotNull()
                    .WithMessage("An active or completed program must have an ActivatedOn date."))
            .Otherwise(() => RuleFor(p => p.ActivatedOn)
                .Empty()
                .When(p => StatusOf(p) is not (null or ProgramStatus.Canceled))
                    .WithMessage("ActivatedOn is only allowed on a program that reached Active."));

        RuleFor(p => p.ActivatedOn)
            .Must((p, activatedOn) => activatedOn is null || p.CreatedOn is null || p.CreatedOn <= activatedOn)
                .WithMessage("ActivatedOn cannot be earlier than CreatedOn.");
    }

    /// <summary>
    /// The row's status, or null when it does not name a real one — the status rule reports that, so the
    /// date rules stay quiet rather than piling a second complaint onto the same row.
    /// </summary>
    private static ProgramStatus? StatusOf(ImportProgramRequest request) =>
        Enum.TryParse<ProgramStatus>(request.Status?.Trim(), ignoreCase: true, out var status) ? status : null;
}
