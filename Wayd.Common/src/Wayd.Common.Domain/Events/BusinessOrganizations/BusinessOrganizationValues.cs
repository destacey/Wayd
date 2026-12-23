using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Models;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>A business organization's descriptive fields, as an event records what an edit replaced.</summary>
public sealed record BusinessOrganizationDetailsValues(string Name, BusinessOrganizationCode Code, string? Description, Guid? LevelLabelId);

/// <summary>One of a business organization's parent periods, as an event records it.</summary>
/// <param name="Id">The period's id.</param>
/// <param name="ParentId">The parent organization.</param>
/// <param name="DateRange">The days beneath the parent, both ends inclusive; no end when none is planned.</param>
public sealed record BusinessOrganizationParentPeriodValues(Guid Id, Guid ParentId, FlexibleDateRange DateRange);
