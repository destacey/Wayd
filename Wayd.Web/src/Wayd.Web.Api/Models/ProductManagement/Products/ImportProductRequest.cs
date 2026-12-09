using CsvHelper;
using Wayd.ProductManagement.Application.Products.Dtos;

namespace Wayd.Web.Api.Models.ProductManagement.Products;

/// <summary>
/// A single CSV row for the product import. <c>ParentImportId</c> must name another row in the same file
/// by its <c>ImportId</c>, or be empty for a root. A product already in the catalog cannot be named as a
/// parent: this import builds a new catalog tree; add single products to an existing one in the app.
/// </summary>
/// <remarks>
/// Rows link by <c>ImportId</c>, not by name, because a tree legitimately holds the same name in two places.
/// </remarks>
[CsvRecord]
public sealed partial class ImportProductRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it, and child rows name it as their <c>ParentImportId</c>. Leave a cell blank and
    /// the row is known by its position instead; a file with parents should fill it. The column itself
    /// must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>What the product, component or service is called. Required; at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the product is and why it exists; at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The product type by name, which must already exist and be active.</summary>
    public string ProductTypeName { get; set; } = default!;

    /// <summary>The <c>ImportId</c> of another row in this file, or empty for a root product.</summary>
    public string? ParentImportId { get; set; }

    /// <summary>The product's identifier in the system that owns it.</summary>
    public string? ExternalId { get; set; }

    /// <summary>
    /// The status by name, which must belong to the product workflow. Defaults to the workflow's
    /// initial status when the cell is blank.
    /// </summary>
    public string? Status { get; set; }

    /// <summary>
    /// The product's tags, as semicolon-separated <c>Category|Tag</c> pairs —
    /// <c>Platform|ios;Platform|android;Compliance|pci-scope</c>.
    /// </summary>
    /// <remarks>
    /// The category travels with each tag because a tag name is unique only within its category: <c>ios</c>
    /// alone identifies nothing. Written the way the screens render a tag, so the file reads like the
    /// product page.
    /// </remarks>
    public string? Tags { get; set; }

    /// <summary>
    /// The teams and teams of teams that work on the product, semicolon-separated, each by team code or
    /// team ID — <c>PAY;MOB;3f2a1c9e-…</c>. Every team named must exist and be active. Leave the cell
    /// blank for a product no team works on. They are linked to this row's product only, never to its
    /// parent or children.
    /// </summary>
    public string? Teams { get; set; }

    public ImportProductDto ToImportProductDto() =>
        new(Name,
            Description,
            ProductTypeName,
            string.IsNullOrWhiteSpace(ParentImportId) ? null : ParentImportId,
            ExternalId,
            Status,
            [.. CsvList.Split(Tags).Select(ParseTag)],
            [.. CsvList.Split(Teams)]);

    /// <summary>
    /// Splits one <c>Category|Tag</c> entry. A malformed entry keeps whatever it has, so the
    /// validator can report it against the column rather than throwing here.
    /// </summary>
    private static ProductTagReference ParseTag(string entry)
    {
        var parts = entry.Split('|', 2, StringSplitOptions.TrimEntries);

        return parts.Length == 2
            ? new ProductTagReference(parts[0], parts[1])
            : new ProductTagReference(string.Empty, entry.Trim());
    }
}

public sealed class ImportProductRequestValidator : CustomValidator<ImportProductRequest>
{
    public ImportProductRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(p => p.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(p => p.Description)
            .MaximumLength(1024);

        RuleFor(p => p.ProductTypeName)
            .NotEmpty();

        RuleFor(p => p.ExternalId)
            .MaximumLength(256);

        // Caught here rather than by the cycle check, which sees only resolved references and would
        // report this as an unresolvable one.
        RuleFor(p => p)
            .Must(p => string.IsNullOrWhiteSpace(p.ParentImportId)
                || !string.Equals(p.ImportId?.Trim(), p.ParentImportId.Trim(), StringComparison.OrdinalIgnoreCase))
                .WithMessage("A product cannot be its own parent.");

        // Reported against the raw column, which is what the author actually wrote — the parsed pairs
        // would name a category the file never mentioned.
        RuleFor(p => p.Tags)
            .Must(t => CsvList.Split(t).All(e => e.Split('|', 2, StringSplitOptions.TrimEntries) is
                [{ Length: > 0 }, { Length: > 0 }]))
                .WithMessage("Each tag must be written as 'Category|Tag', separated by semicolons.");

        RuleFor(p => p.Teams)
            .Must(t => !CsvList.Split(t).Any(ProductTeamEntry.IsEmptyId))
                .WithMessage("A team ID cannot be the empty ID, which names no team.")
            .Must(t => CsvList.Split(t).All(ProductTeamEntry.IsWellFormed))
                .WithMessage("Each team must be a team code or a team ID, separated by semicolons.");
    }
}
