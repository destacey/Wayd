using CsvHelper;

namespace Wayd.Tools.DataGeneration.Cli.Csv;

/// <summary>
/// One row of the business organizations CSV. Headers must match <c>ImportBusinessOrganizationRequest</c> in the API.
/// The parent is named by code, and blank for one directly beneath the top of the tree.
/// </summary>
[CsvRecord]
public sealed partial class BusinessOrganizationCsvRow
{
    /// <summary>The organization's code, which is already this row's natural key.</summary>
    public required string ImportId { get; init; }

    public required string Code { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public string? LevelLabel { get; init; }
    public string? ParentCode { get; init; }
    public required DateOnly StartsOn { get; init; }
    public DateOnly? EndsOn { get; init; }
}
