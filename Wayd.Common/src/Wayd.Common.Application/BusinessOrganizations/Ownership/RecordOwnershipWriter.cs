using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.FeatureManagement;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// The one implementation of <see cref="IRecordOwnershipWriter"/>. Registered by Infrastructure; public because
/// Wolverine's generated handlers construct it.
/// </summary>
public sealed class RecordOwnershipWriter(
    IBusinessOrganizationsDbContext dbContext, IDateTimeProvider dateTimeProvider, IFeatureFlags featureFlags,
    ICurrentPrincipal currentPrincipal) : IRecordOwnershipWriter
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IFeatureFlags _featureFlags = featureFlags;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    /// <inheritdoc/>
    public async Task<Result<IUnitOfWork>> BeginCreation(
        string subjectType, Guid subjectId, Guid organizationId, LocalDate startsOn, EventActor actor, CancellationToken cancellationToken)
    {
        var unitOfWork = await _dbContext.BeginBusinessOrganizationTreeChange(cancellationToken);
        var kept = false;
        try
        {
            var set = await LoadForNewRecords(subjectType, actor, cancellationToken)
                .Bind(owners => owners.Set(subjectId, organizationId, startsOn));
            if (set.IsFailure)
                return Result.Failure<IUnitOfWork>(set.Error);

            kept = true;
            return Result.Success(unitOfWork);
        }
        finally
        {
            // The caller never receives the unit of work to dispose, and its lock would outlast the failure.
            if (!kept)
                await unitOfWork.DisposeAsync();
        }
    }

    /// <inheritdoc/>
    public async Task<Result<NewRecordOwners>> LoadForNewRecords(string subjectType, EventActor actor, CancellationToken cancellationToken)
    {
        var descriptor = Descriptor(subjectType);
        if (!await _featureFlags.IsEnabled(FeatureFlags.Names.BusinessOrganizations, cancellationToken))
            return Result.Failure<NewRecordOwners>(RecordOwnershipErrors.TurnedOff);
        if (!await _currentPrincipal.HasPermission(OwnershipSubjectResolver.ViewPermission, cancellationToken))
            return Result.Failure<NewRecordOwners>(RecordOwnershipErrors.CannotView);

        var organizations = await _dbContext.BusinessOrganizations
            .Include(o => o.ParentPeriods)
            .ToListAsync(cancellationToken);

        return new NewRecordOwners(
            new BusinessOrganizationTree(organizations, []), descriptor, o => _dbContext.RecordOwnerships.Add(o), actor, _dateTimeProvider.Now);
    }

    /// <inheritdoc/>
    public async Task<IUnitOfWork> BeginRemoval(
        string subjectType, IReadOnlyCollection<Guid> subjectIds, EventActor actor, CancellationToken cancellationToken)
    {
        var descriptor = Descriptor(subjectType);
        Guid[] ids = [.. subjectIds.Select(id => RecordOwnership.IdFor(descriptor, id))];

        var unitOfWork = await _dbContext.BeginBusinessOrganizationTreeChange(cancellationToken);
        try
        {
            var ownerships = await _dbContext.RecordOwnerships
                .Include(o => o.Periods)
                .Where(o => ids.Contains(o.Id))
                .ToListAsync(cancellationToken);

            foreach (var ownership in ownerships)
            {
                ownership.Remove(actor, _dateTimeProvider.Now);
                _dbContext.RecordOwnerships.Remove(ownership);
            }

            return unitOfWork;
        }
        catch
        {
            // The caller never receives the unit of work to dispose, and its lock would outlast the failure.
            await unitOfWork.DisposeAsync();
            throw;
        }
    }

    private static OwnershipSubjectTypeDescriptor Descriptor(string subjectType)
    {
        var descriptor = OwnershipSubjectTypes.Resolve(subjectType);
        return descriptor.IsSuccess ? descriptor.Value : throw new ArgumentException(descriptor.Error, nameof(subjectType));
    }
}
