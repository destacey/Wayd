using Wayd.Tools.DataGeneration.Cli.Csv;

namespace Wayd.Tools.DataGeneration.Cli.Generation;

/// <summary>
/// Gives the top of each generated team graph to the business unit of its value stream's domain. The teams beneath
/// inherit it.
/// </summary>
/// <remarks>
/// Nothing here is random. A team that is older than its business unit is owned from the unit's first day; before that it
/// belongs to the top of the tree.
/// </remarks>
public static class TeamOwnerGenerator
{
    /// <summary>Sets the owner on the rows of the top teams.</summary>
    public static void Assign(OrgStructure org, IReadOnlyList<TeamCsvRow> teams, IReadOnlyList<BusinessOrganizationCsvRow> organizations)
    {
        var teamsByCode = teams.ToDictionary(t => t.Code, StringComparer.OrdinalIgnoreCase);
        var organizationsByCode = organizations.ToDictionary(o => o.Code, StringComparer.OrdinalIgnoreCase);

        foreach (var valueStream in org.ValueStreams)
        {
            var owner = organizationsByCode[BusinessOrganizationGenerator.CodeFor(valueStream.Domain)];
            foreach (var code in TopTeamCodes(valueStream))
            {
                var team = teamsByCode[code];
                team.OwnerOrganizationCode = owner.Code;
                team.OwnerStartsOn = team.ActiveDate > owner.StartsOn ? team.ActiveDate : owner.StartsOn;
            }
        }
    }

    /// <summary>The value stream's own team of teams, or the highest tier it has when it has none.</summary>
    private static IEnumerable<string> TopTeamCodes(ValueStreamNode valueStream) =>
        valueStream.TeamCode is not null
            ? [valueStream.TeamCode]
            : valueStream.Arts.SelectMany(a => a.TeamCode is not null ? [a.TeamCode] : a.Teams.Select(t => t.TeamCode));
}
