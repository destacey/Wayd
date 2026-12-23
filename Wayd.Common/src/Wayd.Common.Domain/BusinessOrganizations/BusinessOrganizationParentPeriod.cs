using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Models;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// The days a business organization sits beneath one parent. Changed only through its <see cref="BusinessOrganization"/>.
/// </summary>
public sealed class BusinessOrganizationParentPeriod : BaseAuditableEntity
{
    private BusinessOrganizationParentPeriod() { }

    internal BusinessOrganizationParentPeriod(Guid organizationId, Guid parentId, FlexibleDateRange dateRange)
    {
        OrganizationId = organizationId;
        ParentId = parentId;
        DateRange = dateRange;
    }

    /// <summary>The organization beneath the parent.</summary>
    public Guid OrganizationId { get; private init; }

    /// <summary>The parent organization.</summary>
    public Guid ParentId { get; private set; }

    /// <summary>The days beneath the parent, both ends inclusive; no end when none is planned.</summary>
    public FlexibleDateRange DateRange { get; private set; } = null!;

    /// <summary>Whether the period covers <paramref name="date"/>, both ends inclusive.</summary>
    public bool Includes(LocalDate date) => DateRange.Includes(date);

    internal void Rewrite(Guid parentId, FlexibleDateRange dateRange)
    {
        ParentId = parentId;
        DateRange = dateRange;
    }
}
