using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.Persistence;

/// <summary>
/// The tables of the <c>BusinessOrganizations</c> schema: the company-wide tree of business organizations, their dated
/// parents, and the names given to its levels.
/// </summary>
public interface IBusinessOrganizationsDbContext
{
    /// <summary>
    /// Every business organization, ended ones included. Load <c>ParentPeriods</c> with <c>.Include</c>: without them
    /// an organization reads as though it had no parent and were always active.
    /// </summary>
    DbSet<BusinessOrganization> BusinessOrganizations { get; }

    /// <summary>The names an organization's level can be given.</summary>
    DbSet<BusinessOrganizationLevelLabel> BusinessOrganizationLevelLabels { get; }

    /// <summary>
    /// Begins a unit of work for changing the tree, holding an update lock on all of it until it ends, so changes take
    /// turns: two moves checked at once could each pass and together make a loop or an eighth level. Changes to the
    /// list of level labels take the same turns. Load what is being changed after this returns, so the load sees what
    /// the previous change saved.
    /// </summary>
    Task<IUnitOfWork> BeginBusinessOrganizationTreeChange(CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
