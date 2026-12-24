using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Models;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// The days one business organization is set as a record's owner. Changed only through its <see cref="RecordOwnership"/>.
/// </summary>
public sealed class RecordOwnerPeriod : BaseAuditableEntity
{
    private RecordOwnerPeriod() { }

    internal RecordOwnerPeriod(Guid ownershipId, Guid organizationId, FlexibleDateRange dateRange)
    {
        OwnershipId = ownershipId;
        OrganizationId = organizationId;
        DateRange = dateRange;
    }

    /// <summary>The <see cref="RecordOwnership"/> it is part of.</summary>
    public Guid OwnershipId { get; private init; }

    /// <summary>The business organization set as owner.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>The days it is set for, both ends inclusive; no end on the record's last period.</summary>
    public FlexibleDateRange DateRange { get; private set; } = null!;

    /// <summary>Whether the period covers <paramref name="date"/>, both ends inclusive.</summary>
    public bool Includes(LocalDate date) => DateRange.Includes(date);

    internal void Rewrite(Guid organizationId, FlexibleDateRange dateRange)
    {
        OrganizationId = organizationId;
        // Assigned only when it differs, so an untouched period is not written again.
        if (DateRange != dateRange)
            DateRange = dateRange;
    }
}
