using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// Finds what answers for a kind of record, and whether the caller may set one record's owner: the record's own rule,
/// widened by the permission to manage business organizations and narrowed by a read-only token.
/// </summary>
/// <remarks>Registered by Infrastructure; public because Wolverine's generated handlers construct it.</remarks>
public sealed class OwnershipSubjectResolver(IEnumerable<IOwnershipSubjectType> subjectTypes, ICurrentPrincipal currentPrincipal)
{
    /// <summary>The permission that may set the owner of any record its holder can read.</summary>
    public static readonly string ManagePermission =
        ApplicationPermission.NameFor(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations);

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

        var canAssign = !_currentPrincipal.IsReadOnly
            && (access.CanAssign || await _currentPrincipal.HasPermission(ManagePermission, cancellationToken));

        return canAssign ? found : Result.Failure<IOwnershipSubjectType>(RecordOwnershipErrors.CannotAssign);
    }
}
