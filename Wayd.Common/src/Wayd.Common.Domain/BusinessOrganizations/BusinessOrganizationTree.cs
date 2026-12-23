using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Models;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// Every business organization with its parent periods, which is what the rules about shape are checked against: no
/// organization beneath itself, no parent that is not there, and no more than <see cref="MaxLevels"/> levels, on any day.
/// </summary>
/// <remarks>
/// Build it from every organization with its periods loaded. One left out, or loaded without its periods, makes the
/// checks pass or fail wrongly.
/// </remarks>
public sealed class BusinessOrganizationTree
{
    /// <summary>
    /// The most levels the tree has on any day, counting the root. The tree is the top of the company, not a copy of
    /// its HR hierarchy.
    /// </summary>
    public const int MaxLevels = 7;

    private readonly Dictionary<Guid, BusinessOrganization> _organizations;

    /// <param name="organizations">Every organization, each with its parent periods loaded.</param>
    public BusinessOrganizationTree(IEnumerable<BusinessOrganization> organizations)
    {
        Guard.Against.Null(organizations);
        _organizations = organizations.ToDictionary(o => o.Id);
    }

    /// <summary>Every organization in the tree, on any day.</summary>
    public IReadOnlyCollection<BusinessOrganization> Organizations => _organizations.Values;

    /// <summary>The organization with the id, or null.</summary>
    public BusinessOrganization? Find(Guid id) => _organizations.GetValueOrDefault(id);

    /// <summary>The organization beneath which <paramref name="organization"/> sits on the day; null for the root and when it is not in the tree then.</summary>
    public BusinessOrganization? ParentOn(BusinessOrganization organization, LocalDate date) =>
        organization.ParentPeriodOn(date) is { } period ? Find(period.ParentId) : null;

    /// <summary>The organizations directly beneath <paramref name="organization"/> on the day, by name.</summary>
    public IReadOnlyList<BusinessOrganization> ChildrenOn(BusinessOrganization organization, LocalDate date) =>
        [.. ChildrenByParentOn(date)[organization.Id]];

    /// <summary>
    /// The organizations directly beneath each parent on the day, by name, keyed by the parent's id. For walking the
    /// tree: <see cref="ChildrenOn"/> looks at every organization each time it is called.
    /// </summary>
    public ILookup<Guid, BusinessOrganization> ChildrenByParentOn(LocalDate date) =>
        _organizations.Values
            .Select(o => (Organization: o, Period: o.ParentPeriodOn(date)))
            .Where(c => c.Period is not null)
            .OrderBy(c => c.Organization.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Organization.Key)
            .ToLookup(c => c.Period!.ParentId, c => c.Organization);

    /// <summary>The organizations above <paramref name="organization"/> on the day, root first; empty when it is not in the tree then.</summary>
    public IReadOnlyList<BusinessOrganization> AncestorsOn(BusinessOrganization organization, LocalDate date)
    {
        List<BusinessOrganization> ancestors = [];
        HashSet<Guid> seen = [organization.Id];
        var current = organization;
        while (ParentOn(current, date) is { } parent && seen.Add(parent.Id))
        {
            ancestors.Insert(0, parent);
            current = parent;
        }

        return ancestors;
    }

    /// <summary>Whether any organization has ever been, or is planned to be, beneath this one.</summary>
    public bool IsParentOfAny(Guid organizationId) =>
        _organizations.Values.Any(o => o.ParentPeriods.Any(p => p.ParentId == organizationId));

    internal void Add(BusinessOrganization organization) => _organizations.Add(organization.Id, organization);

    /// <summary>
    /// Whether the organization may have <paramref name="proposed"/> as its periods, checked on every day the tree
    /// changes shape while it is in it.
    /// </summary>
    /// <param name="organization">The organization changing; it need not be in the tree yet.</param>
    /// <param name="proposed">All its periods as they would be, in date order and without gaps.</param>
    internal Result Check(BusinessOrganization organization, IReadOnlyList<ProposedParentPeriod> proposed)
    {
        foreach (var period in proposed)
        {
            if (period.ParentId == organization.Id)
                return Result.Failure("An organization cannot be its own parent.");

            if (Find(period.ParentId) is not { } parent)
                return Result.Failure("The parent organization was not found.");

            if (!parent.IsRoot && !new FlexibleDateRange(parent.StartsOn!.Value, parent.EndsOn).Includes(period.DateRange))
                return Result.Failure($"{parent.Name} is not in the tree for the whole time from {period.DateRange.Start.ToIso()} {(period.DateRange.End is { } end ? $"to {end.ToIso()}" : "on")}, so it cannot be the parent then.");
        }

        var first = proposed[0].DateRange.Start;
        var last = proposed[^1].DateRange.End;

        var childPeriods = _organizations.Values
            .Where(o => o.Id != organization.Id)
            .SelectMany(o => o.ParentPeriods.Where(p => p.ParentId == organization.Id).Select(p => (Child: o, Period: p)))
            .ToList();
        foreach (var (child, period) in childPeriods)
        {
            if (period.DateRange.Start < first)
                return Result.Failure($"{child.Name} is beneath {organization.Name} from {period.DateRange.Start.ToIso()}, so {organization.Name} cannot start later than that.");
            if (last is { } lastDay && period.DateRange.EffectiveEnd > lastDay)
                return Result.Failure($"{child.Name} is still beneath {organization.Name} after {lastDay.ToIso()}. Move or end it first.");
        }

        // An organization leaving never deepens the tree and periods have no gaps, so the shape only needs looking at on
        // the days a period starts.
        var days = _organizations.Values
            .Where(o => o.Id != organization.Id)
            .SelectMany(o => o.ParentPeriods.Select(p => p.DateRange.Start))
            .Concat(proposed.Select(p => p.DateRange.Start))
            .Where(d => d >= first && (last is null || d <= last))
            .Distinct()
            .Order();
        var childrenOf = _organizations.Values
            .Where(o => o.Id != organization.Id)
            .SelectMany(o => o.ParentPeriods)
            .ToLookup(p => p.ParentId);

        foreach (var day in days)
        {
            var level = 1;
            HashSet<Guid> above = [organization.Id];
            Guid? parentId = proposed.First(p => p.Includes(day)).ParentId;
            while (parentId is { } id)
            {
                if (!above.Add(id))
                    return Result.Failure($"{Find(proposed.First(p => p.Includes(day)).ParentId)!.Name} is beneath {organization.Name} on {day.ToIso()}, so it cannot be its parent.");

                level++;
                parentId = Find(id)?.ParentPeriodOn(day)?.ParentId;
            }

            var deepest = level + LevelsBeneath(organization.Id, day, childrenOf, [organization.Id]);
            if (deepest > MaxLevels)
                return Result.Failure($"The tree would have {deepest} levels on {day.ToIso()}. It can have at most {MaxLevels}, counting the root.");
        }

        return Result.Success();
    }

    // The path stops a loop already in the data from recursing until the stack overflows.
    private static int LevelsBeneath(Guid id, LocalDate day, ILookup<Guid, BusinessOrganizationParentPeriod> childrenOf, HashSet<Guid> path)
    {
        var levels = 0;
        foreach (var period in childrenOf[id])
        {
            if (!period.Includes(day) || !path.Add(period.OrganizationId))
                continue;

            levels = Math.Max(levels, 1 + LevelsBeneath(period.OrganizationId, day, childrenOf, path));
            path.Remove(period.OrganizationId);
        }

        return levels;
    }
}

/// <summary>A parent period as a change would leave it, checked before anything is changed.</summary>
internal readonly record struct ProposedParentPeriod(Guid ParentId, FlexibleDateRange DateRange)
{
    public bool Includes(LocalDate date) => DateRange.Includes(date);
}

/// <summary>Writes a day as it is entered, whatever the server's culture.</summary>
internal static class BusinessOrganizationDates
{
    public static string ToIso(this LocalDate date) => NodaTime.Text.LocalDatePattern.Iso.Format(date);
}
