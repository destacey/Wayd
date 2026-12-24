using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Organization.Application.Models;

namespace Wayd.Organization.Application.Teams.Dtos;

/// <summary>The business organization accountable for a team or team of teams on a day.</summary>
/// <param name="Organization">The business organization.</param>
/// <param name="IsSet">
/// Whether someone set it, on this team or on one above it. False when nobody has, and the team belongs to the top of the
/// business organization tree.
/// </param>
/// <param name="InheritedFrom">The team of teams above it that the owner is set on; null when it is set on the team itself or not at all.</param>
public sealed record TeamOwnerDto(BusinessOrganizationReferenceDto Organization, bool IsSet, TeamNavigationDto? InheritedFrom);
