using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Queries;

/// <summary>Reads the whole tree for the queries, which place organizations with the same code that checks changes.</summary>
internal static class BusinessOrganizationTreeReader
{
    /// <summary>Every organization with its periods, untracked and without the records they own.</summary>
    public static async Task<BusinessOrganizationTree> ReadTree(this IBusinessOrganizationsDbContext dbContext, CancellationToken cancellationToken) =>
        new(await dbContext.BusinessOrganizations
            .AsNoTracking()
            .Include(o => o.ParentPeriods)
            .ToListAsync(cancellationToken), []);

    /// <summary>Every organization type's name by its id.</summary>
    public static async Task<Dictionary<Guid, string>> ReadTypeNames(this IBusinessOrganizationsDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.BusinessOrganizationTypes
            .Select(l => new { l.Id, l.Name })
            .ToDictionaryAsync(l => l.Id, l => l.Name, cancellationToken);

    /// <summary>The name of the organization's type, or null when it has none.</summary>
    public static string? TypeOf(this IReadOnlyDictionary<Guid, string> types, BusinessOrganization organization) =>
        organization.TypeId is { } id ? types.GetValueOrDefault(id) : null;
}
