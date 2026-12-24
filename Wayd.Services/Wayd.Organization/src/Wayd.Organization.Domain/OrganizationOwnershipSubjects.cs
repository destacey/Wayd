using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Organization.Domain;

/// <summary>
/// The Organization records a business organization can own.
/// </summary>
/// <remarks>
/// Declared here rather than in Common so ownership carries no Organization vocabulary. The key and the activity
/// aggregate type are persisted on every ownership: <strong>never change either once shipped</strong>, or every team's
/// owner is orphaned.
/// </remarks>
public static class OrganizationOwnershipSubjects
{
    /// <summary>
    /// A team or a team of teams. One subject type for both: they share an id space, an activity log and one hierarchy.
    /// </summary>
    public static readonly OwnershipSubjectTypeDescriptor Team = new("organization.team", "Team", "Team");

    /// <summary>Every Organization subject type, for registration.</summary>
    public static readonly OwnershipSubjectTypeDescriptor[] All = [Team];

    /// <summary>Registers the Organization subject types with <see cref="OwnershipSubjectTypes"/>. Idempotent.</summary>
    public static void Register() => OwnershipSubjectTypes.Register(All);
}
