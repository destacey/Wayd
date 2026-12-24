using Wayd.Common.Models;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>One of a record's owner periods, as an event records it.</summary>
/// <param name="Id">The period's id.</param>
/// <param name="OrganizationId">The business organization set as owner.</param>
/// <param name="DateRange">The days it is set for, both ends inclusive; no end on the last period.</param>
public sealed record RecordOwnerPeriodValues(Guid Id, Guid OrganizationId, FlexibleDateRange DateRange);
