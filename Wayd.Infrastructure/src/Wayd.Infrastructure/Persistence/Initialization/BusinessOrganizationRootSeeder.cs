using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Infrastructure.Persistence.Activities;

namespace Wayd.Infrastructure.Persistence.Initialization;

/// <summary>
/// Creates the top of the business organization tree when there is none, whether or not the feature is turned on, so it
/// is there from the moment the flag is.
/// </summary>
/// <remarks>
/// The creation event is taken off the root so SaveChanges cannot publish it, because Wolverine cannot route while
/// seeders run, before the host starts; its activity entry is written here instead.
/// </remarks>
public class BusinessOrganizationRootSeeder : ICustomSeeder
{
    /// <summary>What the root is called until an admin renames it.</summary>
    public const string Name = "Company";

    /// <summary>The root's code until an admin changes it.</summary>
    public const string Code = "COMPANY";

    public async Task Initialize(WaydDbContext dbContext, IDateTimeProvider dateTimeProvider, CancellationToken cancellationToken)
    {
        if (await dbContext.BusinessOrganizations.AnyAsync(o => o.IsRoot, cancellationToken))
            return;

        var root = BusinessOrganization.CreateRoot(Name, new BusinessOrganizationCode(Code), null, EventActor.System, dateTimeProvider.Now).Value;

        // The event waits for the key, so it is a post-persistence action.
        Action[] raiseCreated = [.. root.PostPersistenceActions];
        root.ClearPostPersistenceActions();
        dbContext.BusinessOrganizations.Add(root);

        // One transaction: a root committed without its activity entry would stay that way.
        try
        {
            await using var unitOfWork = await dbContext.BeginUnitOfWork(cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);

            foreach (var raise in raiseCreated)
                raise();

            var ordinal = 0;
            foreach (var domainEvent in root.DomainEvents)
                dbContext.ActivityLogs.Add(ActivityLogEntryFactory.CreateActivityLogEntry(domainEvent, root, ordinal++, correlationId: null));
            root.ClearDomainEvents();

            await dbContext.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbUpdateErrors.IsUniqueViolation(ex))
        {
            // Another instance starting at the same moment created it. Forget this one, or the next seeder's save would
            // try to insert it again.
            dbContext.ChangeTracker.Clear();
        }
    }
}
