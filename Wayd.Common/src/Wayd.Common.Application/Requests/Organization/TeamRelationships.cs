namespace Wayd.Common.Application.Requests.Organization;

/// <summary>Which place in the team hierarchy, and which owner, a view that spans time gives a team's work.</summary>
public enum TeamRelationships
{
    /// <summary>Each piece of work where its team was, and under the owner it had, on the day the work was done.</summary>
    Historical = 0,

    /// <summary>
    /// All of a team's work where the team is today, and under today's owner. A closed team stays in the last team of
    /// teams it was in.
    /// </summary>
    Current = 1,
}
