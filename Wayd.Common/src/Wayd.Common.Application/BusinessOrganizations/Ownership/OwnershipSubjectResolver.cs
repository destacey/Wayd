using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// Finds what answers for a kind of record, and whether the caller may set one record's owner: the record's own rule,
/// widened by the permission to manage business organizations, and narrowed to callers who can view them and by a
/// read-only token.
/// </summary>
/// <remarks>Registered by Infrastructure; public because Wolverine's generated handlers construct it.</remarks>
public sealed class OwnershipSubjectResolver(IEnumerable<IOwnershipSubjectType> subjectTypes, ICurrentPrincipal currentPrincipal)
{
    /// <summary>The permission that may set the owner of any record its holder can read.</summary>
    public static readonly string ManagePermission =
        ApplicationPermission.NameFor(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations);

    /// <summary>The permission that choosing any owner takes, whatever else allows it.</summary>
    public static readonly string ViewPermission =
        ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.BusinessOrganizations);

    private readonly IEnumerable<IOwnershipSubjectType> _subjectTypes = subjectTypes;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    /// <summary>What answers for a subject type. Fails when none is registered.</summary>
    public Result<IOwnershipSubjectType> Find(string? subjectType)
    {
        var descriptor = OwnershipSubjectTypes.Resolve(subjectType);
        if (descriptor.IsFailure)
            return Result.Failure<IOwnershipSubjectType>(descriptor.Error);

        return _subjectTypes.FirstOrDefault(t => ReferenceEquals(t.Descriptor, descriptor.Value)) is { } found
            ? Result.Success(found)
            : Result.Failure<IOwnershipSubjectType>($"{descriptor.Value.DisplayName} records cannot be owned by a business organization.");
    }

    /// <summary>
    /// What answers for the record, once the caller may set its owner. Fails when the subject type is not registered, the
    /// caller cannot read the record or it does not exist, or they may not set its owner.
    /// </summary>
    public async Task<Result<IOwnershipSubjectType>> FindAssignable(string? subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        var found = Find(subjectType);
        if (found.IsFailure)
            return found;

        var access = await found.Value.Resolve(subjectId, cancellationToken);
        if (access is null)
            return Result.Failure<IOwnershipSubjectType>(RecordOwnershipErrors.SubjectNotFound);

        return await CanAssign(access, cancellationToken)
            ? found
            : Result.Failure<IOwnershipSubjectType>(RecordOwnershipErrors.CannotAssign);
    }

    /// <summary>Whether the caller may set the owner of a record they can read.</summary>
    public async Task<bool> CanAssign(OwnershipSubjectAccess access, CancellationToken cancellationToken) =>
        !_currentPrincipal.IsReadOnly
        && await _currentPrincipal.HasPermission(ViewPermission, cancellationToken)
        && (access.CanAssign || await _currentPrincipal.HasPermission(ManagePermission, cancellationToken));
}
