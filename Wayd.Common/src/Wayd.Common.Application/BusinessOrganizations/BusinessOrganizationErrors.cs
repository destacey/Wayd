using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations;

/// <summary>
/// The failures business organization commands report beside the domain's own rules. An endpoint maps
/// <see cref="IsNotFound"/> to 404, <see cref="Conflict"/> to 409, and anything else to 400.
/// </summary>
public static class BusinessOrganizationErrors
{
    /// <summary>The organization or organization type being changed does not exist.</summary>
    public const string NotFound = "Business organization or organization type not found.";

    /// <summary>Someone else changed the same thing in the moment between reading and saving.</summary>
    public const string Conflict = "Someone else changed this at the same moment. Reload it and try again.";

    /// <summary>A code another organization has, ended ones included.</summary>
    public const string DuplicateCode = "Another business organization already has this code.";

    /// <summary>An organization type name another type has.</summary>
    public const string DuplicateTypeName = "Another organization type already has this name.";

    /// <summary>An organization type id, given for an organization, that no type has.</summary>
    public const string TypeNotFound = "This organization type does not exist. Choose another.";

    /// <summary>A type that is not active, given to an organization that does not have it.</summary>
    public const string TypeInactive = "This organization type is inactive. Choose an active one.";

    /// <summary>Deleting a type organizations have.</summary>
    public const string TypeInUse = "Business organizations have this organization type, so it cannot be deleted. Deactivate it instead.";

    /// <summary>Whether a failure is <see cref="NotFound"/>, or names a parent period the organization does not have.</summary>
    public static bool IsNotFound(string? error) => error is NotFound or BusinessOrganization.PeriodNotFound;

    /// <summary>Whether a failure is <see cref="Conflict"/>.</summary>
    public static bool IsConflict(string? error) => error == Conflict;
}
