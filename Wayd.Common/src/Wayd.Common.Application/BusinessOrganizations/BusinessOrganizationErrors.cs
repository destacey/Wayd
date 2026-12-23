using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations;

/// <summary>
/// The failures business organization commands report beside the domain's own rules. An endpoint maps
/// <see cref="IsNotFound"/> to 404, <see cref="Conflict"/> to 409, and anything else to 400.
/// </summary>
public static class BusinessOrganizationErrors
{
    /// <summary>The organization or level label being changed does not exist.</summary>
    public const string NotFound = "Business organization or level label not found.";

    /// <summary>Someone else changed the same thing in the moment between reading and saving.</summary>
    public const string Conflict = "Someone else changed this at the same moment. Reload it and try again.";

    /// <summary>A code another organization has, ended ones included.</summary>
    public const string DuplicateCode = "Another business organization already has this code.";

    /// <summary>A level label name another label has.</summary>
    public const string DuplicateLabelName = "Another level label already has this name.";

    /// <summary>A level label id, given for an organization, that no label has.</summary>
    public const string LabelNotFound = "This level label does not exist. Choose another.";

    /// <summary>A label that is not active, given to an organization that does not have it.</summary>
    public const string LabelInactive = "This level label is inactive. Choose an active one.";

    /// <summary>Deleting a label organizations have.</summary>
    public const string LabelInUse = "Business organizations have this level label, so it cannot be deleted. Deactivate it instead.";

    /// <summary>Whether a failure is <see cref="NotFound"/>, or names a parent period the organization does not have.</summary>
    public static bool IsNotFound(string? error) => error is NotFound or BusinessOrganization.PeriodNotFound;

    /// <summary>Whether a failure is <see cref="Conflict"/>.</summary>
    public static bool IsConflict(string? error) => error == Conflict;
}
