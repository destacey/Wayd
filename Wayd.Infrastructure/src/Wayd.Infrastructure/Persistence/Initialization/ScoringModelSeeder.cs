using Microsoft.EntityFrameworkCore;
using NodaTime;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Scoring;
using Wayd.Infrastructure.Persistence.Activities;

namespace Wayd.Infrastructure.Persistence.Initialization;

public class ScoringModelSeeder : ICustomSeeder
{
    public async Task Initialize(WaydDbContext dbContext, IDateTimeProvider dateTimeProvider, CancellationToken cancellationToken)
    {
        // Initial seed only: provide a starter WSJF model when no scoring models exist yet.
        // Once any model is present (seeded or admin-created) this seeder stays out of the way.
        if (await dbContext.ScoringModelFamilies.AnyAsync(cancellationToken))
            return;

        var family = CreateWsjfModel(dateTimeProvider.Now);
        BaseAuditableEntity[] created = [family, .. family.Versions];

        // The creation events wait for the keys, so they are post-persistence actions. They are taken off the family
        // and its version so SaveChanges cannot publish them: Wolverine cannot route during InitializeDatabases, which
        // runs before the host starts.
        var raiseCreationEvents = created.Select(entity => (Entity: entity, Raise: entity.PostPersistenceActions.ToArray())).ToArray();
        foreach (var entity in created)
        {
            entity.ClearDomainEvents();
            entity.ClearPostPersistenceActions();
        }

        dbContext.ScoringModelFamilies.Add(family);

        // One transaction: a model committed without its activity would stay that way, because any model
        // existing stops every later run from seeding.
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var unitOfWork = await dbContext.BeginUnitOfWork(cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);

            var ordinal = 0;
            foreach (var (entity, raise) in raiseCreationEvents)
            {
                foreach (var action in raise)
                {
                    action();
                }

                foreach (var domainEvent in entity.DomainEvents)
                {
                    dbContext.ActivityLogs.Add(
                        ActivityLogEntryFactory.CreateActivityLogEntry(domainEvent, entity, ordinal++, correlationId: null));
                }

                entity.ClearDomainEvents();
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            await unitOfWork.CommitAsync(cancellationToken);
        });
    }

    /// <summary>
    /// Weighted Shortest Job First. Business Value, Time Criticality and Risk Reduction /
    /// Opportunity Enablement are rated on a shared relative scale and summed into the Cost of Delay;
    /// Job Size is rated on the same scale, and WSJF = Cost of Delay / Job Size is the primary score.
    /// Seeded as a family with a proposed version 1, so an admin can review and activate it.
    /// </summary>
    private static ScoringModelFamily CreateWsjfModel(Instant timestamp)
    {
        // Modified-Fibonacci relative scale, the conventional choice for WSJF inputs.
        (string Label, decimal Value)[] relativeScale =
        [
            ("1", 1m),
            ("2", 2m),
            ("3", 3m),
            ("5", 5m),
            ("8", 8m),
            ("13", 13m),
            ("20", 20m),
        ];

        return ScoringModelFamily.Create(
            "WSJF",
            "Weighted Shortest Job First. Prioritizes by Cost of Delay relative to Job Size; "
                + "the highest WSJF score is the most economically valuable to deliver next.",
            EventActor.System,
            timestamp,
            scales:
            [
                ("Relative (Fibonacci)", relativeScale),
            ],
            criteria:
            [
                ("Business Value", "BV", "Value to the business or customer of delivering this item.", null, "Relative (Fibonacci)"),
                ("Time Criticality", "TC", "How the value decays over time, or any fixed deadline.", null, "Relative (Fibonacci)"),
                ("Risk Reduction / Opportunity Enablement", "RR", "Risk this reduces or future opportunity it unlocks.", null, "Relative (Fibonacci)"),
                ("Job Size", "JS", "Relative effort or duration to deliver this item.", null, "Relative (Fibonacci)"),
            ],
            outputs:
            [
                ("Cost of Delay", "CoD", "BV + TC + RR", false),
                ("WSJF", "WSJF", "CoD / JS", true),
            ]);
    }
}
