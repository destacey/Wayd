using Wayd.Tools.DataGeneration.Cli.Csv;

namespace Wayd.Tools.DataGeneration.Cli.Generation;

/// <summary>
/// Generates the business organization tree: three divisions beneath the top of the company, a business unit for each
/// domain the value streams cover, and a function for each part of the company outside delivery.
/// </summary>
/// <remarks>
/// Nothing here is random, so the tree follows from the organization and the timeline alone and adding it left every
/// other area's data as it was. One function has ended and one is still to start, so a seeded environment shows both.
/// </remarks>
public sealed class BusinessOrganizationGenerator(OrgStructure org, GenerationContext context)
{
    internal const string Division = "Division";
    internal const string BusinessUnit = "Business Unit";
    internal const string Function = "Function";

    internal const string EndedFunction = "Professional Services";
    internal const string PlannedFunction = "Partnerships";

    /// <summary>The level labels the tree uses, highest first, each with what it means.</summary>
    internal static readonly IReadOnlyList<(string Name, string Description)> LevelLabels =
    [
        (Division, "A major part of the company with its own leadership."),
        (BusinessUnit, "A line of business, accountable for its products and their results."),
        (Function, "A specialist area that serves customers or the rest of the company."),
    ];

    private const int CodeMaxLength = 10;

    private readonly OrgStructure _org = org;
    private readonly GenerationContext _context = context;
    private readonly List<BusinessOrganizationCsvRow> _rows = [];

    public IReadOnlyList<BusinessOrganizationCsvRow> Generate()
    {
        var founded = _context.FoundedOn;
        var daysSinceFounding = _context.AsOf.DayNumber - founded.DayNumber;

        var products = Add("PRODTECH", "Products and Technology", Division, null, founded, description: "Builds and runs what the company sells.");
        var commercial = Add("COMMERCIAL", "Commercial", Division, null, founded, description: "Wins customers and keeps them.");
        var corporate = Add("CORPORATE", "Corporate Services", Division, null, founded, description: "Keeps the company itself running.");

        // One business unit after another over the first half of the company's life, as a growing company adds them.
        var domains = _org.ValueStreams.Select(v => v.Domain).Distinct().ToList();
        for (var i = 0; i < domains.Count; i++)
        {
            var startsOn = founded.AddDays(daysSinceFounding * i / (2 * domains.Count));
            Add(CodeFor(domains[i]), domains[i], BusinessUnit, products, startsOn, description: $"Accountable for the {domains[i]} business.");
        }

        Add("SALES", "Sales", Function, commercial, founded);
        Add("MARKETING", "Marketing", Function, commercial, founded);
        Add("SUCCESS", "Customer Success", Function, commercial, founded);
        Add("SUPPORT", "Customer Support", Function, commercial, founded);
        Add("FINANCE", "Finance", Function, corporate, founded);
        Add("PEOPLE", "People", Function, corporate, founded);
        Add("LEGAL", "Legal", Function, corporate, founded);
        Add("ITOPS", "IT Operations", Function, corporate, founded);

        Add("PROSERV", EndedFunction, Function, commercial, founded, founded.AddDays(daysSinceFounding / 2), "Closed when partners took over implementations.");
        Add("PARTNERS", PlannedFunction, Function, commercial, _context.AsOf.AddMonths(3), description: "Starts next quarter.");

        return _rows;
    }

    private string Add(
        string code, string name, string levelLabel, string? parentCode, DateOnly startsOn, DateOnly? endsOn = null, string? description = null)
    {
        _rows.Add(new BusinessOrganizationCsvRow
        {
            ImportId = code,
            Code = code,
            Name = name,
            Description = description,
            LevelLabel = levelLabel,
            ParentCode = parentCode,
            StartsOn = startsOn,
            EndsOn = endsOn,
        });

        return code;
    }

    /// <summary>A domain's first ten letters and digits, in upper case.</summary>
    internal static string CodeFor(string domain) =>
        new string([.. domain.Where(char.IsAsciiLetterOrDigit).Take(CodeMaxLength)]).ToUpperInvariant();
}
