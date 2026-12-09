using CsvHelper;
using Wayd.Common.Domain.Enums.StrategicManagement;
using Wayd.StrategicManagement.Application.StrategicThemes.Dtos;

namespace Wayd.Web.Api.Models.StrategicManagement.StrategicThemes;

/// <summary>
/// A single CSV row for the strategic theme import.
/// </summary>
[CsvRecord]
public sealed partial class ImportStrategicThemeRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it. Leave a cell blank and the row is known by its position instead, but the
    /// column itself must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>The theme's name, highlighting its focus or priority. Required; at most 64 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the theme is and why it matters. Required; at most 1024 characters.</summary>
    public string Description { get; set; } = default!;

    /// <summary>
    /// The theme's state on creation: <c>Proposed</c>, <c>Active</c> or <c>Archived</c>, case-insensitively.
    /// Set directly rather than through the activate and archive transitions.
    /// </summary>
    [CsvValues(typeof(StrategicThemeState))]
    public string State { get; set; } = nameof(StrategicThemeState.Active);

    public ImportStrategicThemeDto ToImportStrategicThemeDto()
    {
        var state = Enum.Parse<StrategicThemeState>(State.Trim(), ignoreCase: true);

        return new ImportStrategicThemeDto(Name, Description, state);
    }
}

public sealed class ImportStrategicThemeRequestValidator : CustomValidator<ImportStrategicThemeRequest>
{
    public ImportStrategicThemeRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(64);

        RuleFor(t => t.Description)
            .NotEmpty()
            .MaximumLength(1024);

        RuleFor(t => t.State)
            .NotEmpty()
            .Must(s => Enum.TryParse<StrategicThemeState>(s.Trim(), ignoreCase: true, out _))
                .WithMessage("State must be one of 'Proposed', 'Active' or 'Archived'.");
    }
}
