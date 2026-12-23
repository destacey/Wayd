using Wayd.Tools.DataGeneration.Cli.Csv;

namespace Wayd.Tools.DataGeneration.Cli.Generation;

/// <summary>
/// The generated organization, as the CSV row sets the API import endpoints consume, and the metrics of the delivery
/// teams that keep a set of their own, team by team; a team with none shows the default set. The business organizations
/// are the parts of the company that are accountable, which are not its teams.
/// </summary>
public sealed record GeneratedOrg(
    IReadOnlyList<EmployeeCsvRow> Employees,
    IReadOnlyList<TeamCsvRow> Teams,
    IReadOnlyList<TeamMembershipCsvRow> TeamMemberships,
    IReadOnlyList<TeamMemberCsvRow> Members,
    IReadOnlyList<string> RoleNames,
    OrgStructure Structure,
    IReadOnlyList<TeamMetricChoiceModel> MetricSets,
    IReadOnlyList<BusinessOrganizationCsvRow> BusinessOrganizations);
