using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// The failures setting a record's owner reports beside the domain's own rules. An endpoint maps those
/// <see cref="IsNotFound"/> names to 404, those <see cref="IsForbidden"/> names to 403,
/// <see cref="BusinessOrganizationErrors.Conflict"/>, a collision with another change, to 409, and anything else to 400.
/// </summary>
public static class RecordOwnershipErrors
{
    /// <summary>The record does not exist, or the caller cannot read it.</summary>
    public const string SubjectNotFound = "The record was not found.";

    /// <summary>The caller can read the record but not set its owner.</summary>
    public const string CannotAssign = "You cannot set this record's business organization. It takes permission to change the record or to manage business organizations.";

    /// <summary>Setting an owner from a day on which the record inherits one.</summary>
    public const string HasParent = "This record has a parent on that day and inherits its business organization. Set it at the top of the hierarchy instead.";

    /// <summary>Whether a failure is <see cref="SubjectNotFound"/>, or names an owner period the record does not have.</summary>
    public static bool IsNotFound(string? error) => error is SubjectNotFound or RecordOwnership.PeriodNotFound;

    /// <summary>Whether a failure is <see cref="CannotAssign"/>.</summary>
    public static bool IsForbidden(string? error) => error == CannotAssign;
}
