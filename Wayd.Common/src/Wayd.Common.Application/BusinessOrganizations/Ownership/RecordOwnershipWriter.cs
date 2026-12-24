using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// The one implementation of <see cref="IRecordOwnershipWriter"/>. Registered by Infrastructure; public because
/// Wolverine's generated handlers construct it.
/// </summary>
public sealed class RecordOwnershipWriter(IBusinessOrganizationsDbContext dbContext, IDateTimeProvider dateTimeProvider) : IRecordOwnershipWriter
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    /// <inheritdoc/>
    public async Task<IUnitOfWork> BeginRemoval(
        string subjectType, IReadOnlyCollection<Guid> subjectIds, EventActor actor, CancellationToken cancellationToken)
    {
        var descriptor = OwnershipSubjectTypes.Resolve(subjectType);
        if (descriptor.IsFailure)
            throw new ArgumentException(descriptor.Error, nameof(subjectType));

        Guid[] ids = [.. subjectIds.Select(id => RecordOwnership.IdFor(descriptor.Value, id))];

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
}
