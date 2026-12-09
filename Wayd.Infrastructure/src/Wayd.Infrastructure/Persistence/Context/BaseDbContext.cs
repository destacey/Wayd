using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using NodaTime.Serialization.SystemTextJson;
using Wayd.Common.Domain.Activities;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Infrastructure.Common.Services;
using Wayd.Infrastructure.Messaging;
using Wayd.Infrastructure.Persistence.Activities;
using Wayd.Infrastructure.Persistence.Extensions;
using NodaTime;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Runtime;

namespace Wayd.Infrastructure.Persistence.Context;

public abstract class BaseDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string, IdentityUserClaim<string>, ApplicationUserRole, IdentityUserLogin<string>, ApplicationRoleClaim, IdentityUserToken<string>>
{
    protected readonly ICurrentUser _currentUser;
    protected readonly IDateTimeProvider _dateTimeProvider;
    private readonly DatabaseSettings _dbSettings;
    private readonly IEventPublisher _events;
    private readonly IDbContextOutbox _outbox;
    private readonly IRequestCorrelationIdProvider _requestCorrelationIdProvider;

    /// <summary>
    /// Numbers the activity log entries this context writes, so their recorded order is the order the events
    /// were raised in. It has to be counted here: the events of one command are stamped microseconds apart or
    /// share a timestamp outright, and EF sorts the inserts of a save by primary key — a Guid — so the order
    /// the rows reach the table says nothing about the order they were raised. Runs across saves rather than
    /// resetting per drain, so that two batches of one command cannot both start at zero.
    /// </summary>
    private int _activityOrdinal;

    /// <summary>
    /// Entities a save is about to delete. EF detaches them once the save commits, so the post-persistence
    /// actions and the event drain, which both run after it, cannot find them in the change tracker — and the
    /// event recording a record's own deletion is raised on exactly the entity being deleted.
    /// </summary>
    private readonly List<IEntity> _deletedEntities = [];

    /// <summary>
    /// Set while a preflight's rolled-back transaction is open: events are recorded in the activity log but never
    /// delivered.
    /// </summary>
    private bool _holdEventsBack;

    /// <summary>
    /// What a save still owes once its rows are committed: the inline events to dispatch and whether the
    /// outbox has envelopes to hand to the sending agents.
    /// </summary>
    /// <remarks>
    /// Held on the context rather than in locals because the save that raises them is often not the one that
    /// commits: <see cref="HandleAuditingAfterSaveChangesAsync"/> re-enters <see cref="SaveChangesAsync"/>,
    /// and it is that inner call which drains the aggregates. Both dispatch paths reach handlers that commit
    /// on their own connections, so neither may run while the rows they describe are still uncommitted.
    /// </remarks>
    private readonly List<IEvent> _pendingInlineEvents = [];
    private bool _pendingOutboxFlush;

    protected BaseDbContext(DbContextOptions options, ICurrentUser currentUser, IDateTimeProvider dateTimeProvider, IOptions<DatabaseSettings> dbSettings, IEventPublisher events, IDbContextOutbox outbox, IRequestCorrelationIdProvider requestCorrelationIdProvider)
        : base(options)
    {
        _currentUser = currentUser;
        _dateTimeProvider = dateTimeProvider;
        _dbSettings = dbSettings.Value;
        _events = events;
        _outbox = outbox;
        _requestCorrelationIdProvider = requestCorrelationIdProvider;

        // The outbox is scoped, so one context and one outbox serve every save of a request or message, and
        // each commit flushes it. Wolverine's default (OnlyOnce) sends only the first flush and drops every
        // envelope enlisted after it with nothing but a warning: their rows are committed, but they are never
        // handed to their queues. An import saves once per chunk, so it would deliver only its first chunk's events.
        if (outbox is MessageContext messageContext)
            messageContext.MultiFlushMode = MultiFlushMode.AllowMultiples;

        // Owned entities are soft deleted correctly only when cascades run at save time.
        ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
        ChangeTracker.DeleteOrphansTiming = CascadeTiming.OnSaveChanges;
    }

    // Used by Dapper
    public IDbConnection Connection => Database.GetDbConnection();

    public DbSet<Trail> AuditTrails => Set<Trail>();
    public DbSet<ActivityLogEntry> ActivityLogs => Set<ActivityLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // QueryFilters need to be applied before base.OnModelCreating
        modelBuilder.AppendGlobalQueryFilter<ISoftDelete>(s => !s.IsDeleted);

        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ISystemAuditable).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType).Property<Instant>("SystemCreated");
                modelBuilder.Entity(entityType.ClrType).Property<string?>("SystemCreatedBy").HasMaxLength(450);
                modelBuilder.Entity(entityType.ClrType).Property<Instant>("SystemLastModified");
                modelBuilder.Entity(entityType.ClrType).Property<string?>("SystemLastModifiedBy").HasMaxLength(450);
            }
        }

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ISoftDelete).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType).Property(nameof(ISoftDelete.DeletedBy)).HasMaxLength(450);
            }
        }
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Off unless a deployment opts in (Development does): on, every failed command logs every parameter —
        // for a bulk sync, thousands of names and email addresses — leaking personal data and burying the exception.
        if (_dbSettings.EnableSensitiveDataLogging)
            optionsBuilder.EnableSensitiveDataLogging();

        // The ceiling is set on the provider rather than through Database.SetCommandTimeout, which cannot be
        // called here: touching an instance member inside OnConfiguring throws. An operation that
        // legitimately runs longer raises it for its own scope through WithCommandTimeout.
        optionsBuilder.UseDatabase(
            _dbSettings.DBProvider!, _dbSettings.ConnectionString!, _dbSettings.CommandTimeoutSeconds);
    }

    /// <summary>
    /// Raises this context's command timeout until the returned handle is disposed, then puts back whatever
    /// it was.
    /// </summary>
    /// <remarks>
    /// For the operations whose size is bounded by something other than a request: the migration run, and an
    /// import, whose file is bounded only by its row cap. Never lowers it — a caller asking for less than the
    /// context already allows gets the context's value, so this cannot be used to tighten a limit somewhere
    /// the ceiling was raised deliberately.
    /// </remarks>
    public IDisposable WithCommandTimeout(TimeSpan timeout)
    {
        var previous = Database.GetCommandTimeout();

        // Zero is ADO.NET's "no timeout", so it is the highest setting there is, not the lowest — comparing
        // numerically would take a context configured to wait forever and cap it.
        var alreadyUnbounded = previous == 0;

        if (!alreadyUnbounded && timeout.TotalSeconds > (previous ?? 0))
            Database.SetCommandTimeout(timeout);

        return new CommandTimeoutScope(this, previous);
    }

    private sealed class CommandTimeoutScope(BaseDbContext context, int? previous) : IDisposable
    {
        public void Dispose() => context.Database.SetCommandTimeout(previous);
    }

    /// <summary>
    /// Saves the tracked changes and everything that records them — audit trails, activity log entries and
    /// outbox envelopes — as one transaction.
    /// </summary>
    /// <remarks>
    /// The transaction is the point: without it, a failure after the entities commit (an audit trail, an
    /// envelope) would keep the rows and silently discard every event they raised. A durable event is only as
    /// good as the transaction its envelope shares with the row it describes, the guarantee
    /// <c>DurableEventRoutes</c> relies on.
    /// <para>
    /// An already-open transaction is joined, never nested: a preflight, the tenant rebind and two seeders
    /// each own one, and <see cref="HandleAuditingAfterSaveChangesAsync"/> re-enters this method inside the
    /// one opened here. Only the call that opened it commits and then dispatches — see
    /// <see cref="_pendingInlineEvents"/> for why the dispatch cannot happen where the events are raised.
    /// </para>
    /// <para>
    /// Opening the transaction here rules out a retrying execution strategy: since EF Core 6 a save runs
    /// through the configured strategy, and a retrying one refuses a user transaction it did not start
    /// (<c>ExecutionStrategyExistingTransaction</c>). Turning on <c>EnableRetryOnFailure</c> would therefore
    /// break every save in the application, not just the ones that retry. A seeder's
    /// <c>CreateExecutionStrategy</c> does not make retries available.
    /// </para>
    /// </remarks>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = new CancellationToken())
    {
        // Whether this call answers for the work, which is not the same as whether it opened a transaction:
        // the in-memory provider used by some tests has none to open, and a save there is one operation
        // anyway. Either way the call that took responsibility is the one that dispatches.
        var ownsScope = Database.CurrentTransaction is null;
        var transaction = ownsScope && Database.IsRelational()
            ? await Database.BeginTransactionAsync(cancellationToken)
            : null;

        var committed = false;

        try
        {
            var result = await SaveChangesWithin(cancellationToken);

            // A joined transaction leaves the commit, and everything owed after it, to the scope that owns it.
            if (!ownsScope)
                return result;

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            committed = true;

            // Deliberately after the flag: an inline handler throws its own exception through, and the rows
            // it describes are committed either way. Rolling back here would fail on a finished transaction
            // and replace the handler's exception with that failure.
            await DispatchAfterCommit();

            return result;
        }
        finally
        {
            // Disposing an uncommitted transaction rolls it back, and does so without throwing over a
            // connection that is already broken — which an explicit rollback here would.
            if (transaction is not null)
                await transaction.DisposeAsync();

            // Nothing the attempt staged is committed, so nothing it raised may be delivered either.
            if (ownsScope && !committed)
                await DiscardUndelivered();
        }
    }

    /// <summary>
    /// Drops everything raised since the last delivery, for work that was rolled back. Runs after the transaction
    /// is disposed, so the outbox finds none of its own to roll back.
    /// </summary>
    private async Task DiscardUndelivered()
    {
        _pendingInlineEvents.Clear();
        _pendingOutboxFlush = false;

        // The outbox holds each envelope in memory as well as in the change tracker, and a rollback removes only
        // the row. Kept, the next save's flush would deliver an event about data that was never committed.
        if (_outbox is MessageContext messageContext)
            await messageContext.ClearAllAsync();
    }

    /// <summary>
    /// Opens a transaction spanning several saves, which commit together and dispatch their events once.
    /// </summary>
    /// <remarks>
    /// The way to span saves; never <c>Database.BeginTransactionAsync</c>. A save that joins a transaction it
    /// did not open cannot know when the rows became durable, so it leaves its events queued, and a caller who
    /// commits without dispatching strands them. Committing through the scope cannot leave that step out;
    /// <c>TransactionScopeTests</c> fails on a raw <c>BeginTransactionAsync</c> outside the context.
    /// <para>
    /// A scope that is disposed without committing rolls back, so an early return or a throw discards the work
    /// rather than leaving the transaction open on the connection.
    /// </para>
    /// </remarks>
    public async Task<UnitOfWork> BeginUnitOfWork(CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is not null)
            throw new InvalidOperationException("A unit of work cannot start inside a transaction that is already open.");

        // Null on the in-memory provider, which has no transactions. There the scope is inert: each save
        // inside it sees no open transaction, so each owns itself and dispatches as it goes, exactly as it
        // would without the scope. Only a relational provider gets the grouping this exists for.
        var transaction = Database.IsRelational()
            ? await Database.BeginTransactionAsync(cancellationToken)
            : null;

        return new UnitOfWork(this, transaction);
    }

    /// <summary>
    /// A transaction over several saves. Commit through it; disposing without committing rolls back.
    /// </summary>
    public sealed class UnitOfWork(BaseDbContext context, IDbContextTransaction? transaction) : IUnitOfWork
    {
        private readonly BaseDbContext _context = context;
        private readonly IDbContextTransaction? _transaction = transaction;
        private bool _committed;

        /// <summary>Commits every save made in this scope, then delivers what they raised.</summary>
        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            if (_transaction is not null)
                await _transaction.CommitAsync(cancellationToken);

            _committed = true;

            await _context.DispatchAfterCommit();
        }

        public async ValueTask DisposeAsync()
        {
            // Disposing rolls an uncommitted transaction back, and unlike an explicit rollback it does not
            // throw over a connection that is already gone — nor over one whose commit failed partway, which
            // leaves a transaction that is finished as far as the client is concerned.
            if (_transaction is not null)
                await _transaction.DisposeAsync();

            if (_committed)
                return;

            // Nothing was committed, so nothing raised inside may be delivered.
            await _context.DiscardUndelivered();
        }
    }

    /// <summary>Hands the committed work to its subscribers. Runs only after the rows are durable.</summary>
    private async Task DispatchAfterCommit()
    {
        if (_pendingOutboxFlush)
        {
            _pendingOutboxFlush = false;

            // Flushed before the inline dispatch so a durable event is on its way even if an inline handler
            // throws; the durable path has its own retry/dead-letter policy.
            await _outbox.FlushOutgoingMessagesAsync();
        }

        if (_pendingInlineEvents.Count == 0)
            return;

        var inlineEvents = _pendingInlineEvents.ToArray();
        _pendingInlineEvents.Clear();

        foreach (var inlineEvent in inlineEvents)
        {
            await _events.PublishAsync(inlineEvent);
        }
    }

    private async Task<int> SaveChangesWithin(CancellationToken cancellationToken)
    {
        CollectStatusTransitions();

        var auditEntries = HandleAuditingBeforeSaveChanges(_currentUser.GetUserId(), _requestCorrelationIdProvider.CorrelationId);

        // After the auditing pass, which turns a soft delete back into a modification that stays tracked.
        _deletedEntities.AddRange(ChangeTracker.Entries<IEntity>()
            .Where(e => e.State == EntityState.Deleted)
            .Select(e => e.Entity));

        int result;
        try
        {
            result = await base.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Nothing was deleted, and a caller that catches this may abandon the delete. Kept, these entities
            // would have their events drained by the context's next successful save.
            _deletedEntities.Clear();
            throw;
        }

        await HandleAuditingAfterSaveChangesAsync(auditEntries, cancellationToken);

        // Post-persistence events run after the save: several capture a database-generated Key (e.g.
        // TeamCreatedEvent), which is still 0 before it. Actions and events are drained as they run, so when
        // HandleAuditingAfterSaveChangesAsync re-entered SaveChanges, they ran there and this pass is a no-op.
        ExecutePostPersistenceActions();

        // Route the raised events (see DurableEventRoutes): durable events are enlisted in the Wolverine EF
        // Core outbox (their OutgoingMessage envelope rows are staged into this change tracker, then committed
        // by the second save below); inline events are dispatched synchronously after the commit, preserving
        // read-your-writes for the cross-domain replication projections. Events are drained from the aggregates
        // as they are routed.
        var (inlineEvents, enrolledDurableEvents, enrolledActivityLogs) = await EnlistDomainEvents();

        // Writes the staged envelope and activity log rows. A second call to the base save rather than the
        // first because the post-persistence events above needed the keys the first one assigned; both are
        // inside the one transaction the caller opened, so the rows and what records them still commit together.
        if (enrolledDurableEvents || enrolledActivityLogs)
        {
            await base.SaveChangesAsync(cancellationToken);
        }

        // Owed until the commit, which may belong to an outer call.
        _pendingOutboxFlush |= enrolledDurableEvents;
        _pendingInlineEvents.AddRange(inlineEvents);

        return result;
    }

    /// <summary>
    /// Opens a transaction that disposing always rolls back: saves inside it run and record their activity
    /// entries, but nothing commits and no event is delivered.
    /// </summary>
    public async Task<IAsyncDisposable> BeginPreflight(CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is not null)
            throw new InvalidOperationException("A preflight cannot start inside a transaction that is already open.");

        var transaction = await Database.BeginTransactionAsync(cancellationToken);
        _holdEventsBack = true;

        return new PreflightScope(this, transaction);
    }

    private sealed class PreflightScope(BaseDbContext context, IDbContextTransaction transaction) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                // Not the caller's token: a cancelled preflight has to roll back all the same.
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch (Exception)
            {
                // Swallowed so it cannot replace the exception that is usually why the rollback failed: a
                // broken connection or an aborted transaction. Nothing is lost by it, because the transaction
                // is never committed — the server discards it when the connection or the dispose below ends it.
            }
            finally
            {
                await transaction.DisposeAsync();

                // The tracked entities, and any events still queued on them, describe rows that no longer exist.
                context.ChangeTracker.Clear();
                context._deletedEntities.Clear();
                context._holdEventsBack = false;
                await context.DiscardUndelivered();
            }
        }
    }

    private List<AuditTrail> HandleAuditingBeforeSaveChanges(string userId, string correlationId)
    {
        var timestamp = _dateTimeProvider.Now;
        foreach (var entry in ChangeTracker.Entries()
            .Where(e => e.Entity is ISystemAuditable or ISoftDelete)
            .ToList())
        {

            if (entry.State == EntityState.Added)
            {
                if (entry.Entity is ISystemAuditable)
                {
                    entry.Property("SystemCreated").CurrentValue = timestamp;
                    entry.Property("SystemCreatedBy").CurrentValue = userId;
                }
            }

            if (entry.State == EntityState.Added || entry.State == EntityState.Modified || entry.HasChangedOwnedEntities())
            {
                if (entry.Entity is ISystemAuditable)
                {
                    entry.Property("SystemLastModified").CurrentValue = timestamp;
                    entry.Property("SystemLastModifiedBy").CurrentValue = userId;
                }
            }

            if (entry.State == EntityState.Deleted && entry.Entity is ISoftDelete softDelete)
            {
                softDelete.IsDeleted = true;
                softDelete.DeletedBy = userId;
                softDelete.Deleted = timestamp;
                entry.State = EntityState.Modified;
            }
        }

        ChangeTracker.DetectChanges();

        var trailEntries = new List<AuditTrail>();

        var auditableEntries = ChangeTracker.Entries()
            .Where(e =>
                e.Entity is ISystemAuditable
                && (e.State is EntityState.Added or EntityState.Deleted or EntityState.Modified
                    || e.HasChangedOwnedEntities()))
            .ToList();

        foreach (var entry in auditableEntries)
        {
            // TODO: Fix the table name.  Currently, it is returning the class name, not the table name which may be different due to mappings.
            var trailEntry = new AuditTrail(entry, _dateTimeProvider)
            {
                SchemaName = entry.Metadata.GetSchema(),
                TableName = entry.Entity.GetType().Name,
                UserId = userId,
                CorrelationId = correlationId,

                // From the state, not the properties: the loop below skips keys, so a join entity whose every
                // property is in its composite key would otherwise be written as Type="None". Only a modification
                // is decided by the properties, because an update that changed nothing is dropped further down.
                TrailType = entry.State switch
                {
                    EntityState.Added => TrailType.Create,
                    EntityState.Deleted => TrailType.Delete,
                    _ => TrailType.None,
                }
            };
            trailEntries.Add(trailEntry);
            var processedComplexProperties = new HashSet<string>();

            foreach (var property in entry.Properties)
            {
                if (property.IsTemporary)
                {
                    trailEntry.TemporaryProperties.Add(property);
                    continue;
                }

                string propertyName = property.Metadata.Name;
                if (property.Metadata.IsPrimaryKey())
                {
                    trailEntry.KeyValues[propertyName] = property.CurrentValue;
                    continue;
                }

                // Skip properties that belong to complex types - we'll handle them separately
                if (property.Metadata.DeclaringType is Microsoft.EntityFrameworkCore.Metadata.IComplexType)
                {
                    continue;
                }

                // Skip the system audit bookkeeping columns. The trail row already records who and
                // when in its own UserId and DateTime, so copying them into the payload duplicates
                // the row's own metadata on every entity.
                if (IsSystemAuditProperty(property.Metadata))
                {
                    continue;
                }

                // Values go through AuditTrailValues, never straight from the entry: a property protected in its
                // own column is recorded as the column stores it, and an excluded one is not recorded at all.
                switch (entry.State)
                {
                    // Added and Deleted take their type from the state, set above.
                    case EntityState.Added:
                        if (AuditTrailValues.TryGet(property, current: true, out var addedValue))
                            trailEntry.NewValues[propertyName] = addedValue;
                        break;

                    case EntityState.Deleted:
                        if (AuditTrailValues.TryGet(property, current: false, out var deletedValue))
                            trailEntry.OldValues[propertyName] = deletedValue;
                        break;

                    case EntityState.Modified:
                        // TODO: IsModified appears to always be true
                        if (property.IsModified && ((property.OriginalValue is null && property.CurrentValue is not null) || property.OriginalValue?.Equals(property.CurrentValue) == false))
                        {
                            trailEntry.ChangedColumns.Add(propertyName);
                            trailEntry.TrailType = TrailType.Update;
                            if (AuditTrailValues.TryGet(property, current: false, out var originalValue))
                                trailEntry.OldValues[propertyName] = originalValue;
                            if (AuditTrailValues.TryGet(property, current: true, out var currentValue))
                                trailEntry.NewValues[propertyName] = currentValue;
                        }
                        break;
                }
            }

            // Include complex properties in the audit trail
            foreach (var complexProperty in entry.ComplexProperties)
            {
                string complexPropertyName = complexProperty.Metadata.Name;
                if (processedComplexProperties.Contains(complexPropertyName))
                    continue;

                processedComplexProperties.Add(complexPropertyName);

                switch (entry.State)
                {
                    case EntityState.Added:
                        trailEntry.NewValues[complexPropertyName] = GetComplexPropertyValues(complexProperty, isCurrentValue: true);
                        break;

                    case EntityState.Deleted:
                        trailEntry.OldValues[complexPropertyName] = GetComplexPropertyValues(complexProperty, isCurrentValue: false);
                        break;

                    case EntityState.Modified:
                        var hasChanges = complexProperty.Properties.Any(p =>
                            p.IsModified &&
                            ((p.OriginalValue is null && p.CurrentValue is not null) ||
                             p.OriginalValue?.Equals(p.CurrentValue) == false));

                        if (hasChanges)
                        {
                            trailEntry.ChangedColumns.Add(complexPropertyName);
                            trailEntry.OldValues[complexPropertyName] = GetComplexPropertyValues(complexProperty, isCurrentValue: false);
                            trailEntry.NewValues[complexPropertyName] = GetComplexPropertyValues(complexProperty, isCurrentValue: true);
                        }
                        break;
                }
            }

            // Include owned entities in the audit trail
            foreach (var reference in entry.References.Where(r => r.TargetEntry != null && r.TargetEntry.Metadata.IsOwned()))
            {
                var ownedEntry = reference.TargetEntry!;
                string navigationName = reference.Metadata.Name;

                switch (entry.State)
                {
                    case EntityState.Added:
                        if (ownedEntry.State == EntityState.Added)
                        {
                            trailEntry.NewValues[navigationName] = GetOwnedEntityValues(ownedEntry, isCurrentValue: true);
                        }
                        break;

                    case EntityState.Deleted:
                        if (ownedEntry.State == EntityState.Deleted)
                        {
                            trailEntry.OldValues[navigationName] = GetOwnedEntityValues(ownedEntry, isCurrentValue: false);
                        }
                        break;

                    case EntityState.Modified:
                        if (ownedEntry.State == EntityState.Added)
                        {
                            trailEntry.ChangedColumns.Add(navigationName);
                            trailEntry.NewValues[navigationName] = GetOwnedEntityValues(ownedEntry, isCurrentValue: true);
                        }
                        else if (ownedEntry.State == EntityState.Modified)
                        {
                            var hasChanges = ownedEntry.Properties.Any(p =>
                                p.IsModified &&
                                ((p.OriginalValue is null && p.CurrentValue is not null) ||
                                 p.OriginalValue?.Equals(p.CurrentValue) == false));

                            if (hasChanges)
                            {
                                trailEntry.ChangedColumns.Add(navigationName);
                                trailEntry.OldValues[navigationName] = GetOwnedEntityValues(ownedEntry, isCurrentValue: false);
                                trailEntry.NewValues[navigationName] = GetOwnedEntityValues(ownedEntry, isCurrentValue: true);
                            }
                        }
                        else if (ownedEntry.State == EntityState.Deleted)
                        {
                            trailEntry.ChangedColumns.Add(navigationName);
                            trailEntry.OldValues[navigationName] = GetOwnedEntityValues(ownedEntry, isCurrentValue: false);
                        }
                        break;
                }
            }

            // set trailtype to SoftDelete if the entity is soft deleted
            if (entry.State == EntityState.Modified && entry.Entity is ISoftDelete softDeleteEntity && softDeleteEntity.IsDeleted
                    && trailEntry.OldValues.TryGetValue("IsDeleted", out var oldIsDeletedValue) && oldIsDeletedValue is not null && (bool)oldIsDeletedValue == false)
            {
                trailEntry.TrailType = TrailType.SoftDelete;
            }

            // An un-delete (IsDeleted true -> false) is a Restore. No code path sets IsDeleted = false yet;
            // classified here, a restore is audited instead of being dropped as an empty update below.
            if (entry.State == EntityState.Modified && entry.Entity is ISoftDelete restoredEntity && !restoredEntity.IsDeleted
                    && trailEntry.OldValues.TryGetValue("IsDeleted", out var priorIsDeletedValue) && priorIsDeletedValue is not null && (bool)priorIsDeletedValue == true)
            {
                trailEntry.TrailType = TrailType.Restore;
            }

            // Drop the soft-delete bookkeeping, which TrailType and the row's own UserId and DateTime repeat.
            // Keep this after the classification above, which reads OldValues["IsDeleted"]: filtered inside the
            // property loop, every soft delete would be classified as an Update. Matched by name because these
            // are ISoftDelete's own properties, not shadow properties.
            foreach (var name in _softDeletePropertyNames)
            {
                trailEntry.OldValues.Remove(name);
                trailEntry.NewValues.Remove(name);
                trailEntry.ChangedColumns.Remove(name);
            }
        }

        // Drop an update whose only delta was a filtered-out column (a system audit column): it carries no
        // user-meaningful change. Match on Modified state, not TrailType.Update: an entry whose every change was
        // filtered out never had its type assigned and is still None. Creates and hard deletes are always kept,
        // and so are soft deletes and restores, whose trail type is itself the record of what happened.
        trailEntries.RemoveAll(e =>
            e.Entry.State == EntityState.Modified
            && e.TrailType is not (TrailType.SoftDelete or TrailType.Restore)
            && e.ChangedColumns.Count == 0
            && e.NewValues.Count == 0
            && e.OldValues.Count == 0);

        // The complex-property and owned-entity blocks record changes without setting TrailType, so an update whose
        // only delta is there is still None here; mark it an Update.
        foreach (var entry in trailEntries)
        {
            if (entry.Entry.State == EntityState.Modified
                && entry.TrailType == TrailType.None
                && (entry.ChangedColumns.Count > 0 || entry.NewValues.Count > 0 || entry.OldValues.Count > 0))
            {
                entry.TrailType = TrailType.Update;
            }
        }

        foreach (var auditEntry in trailEntries.Where(e => !e.HasTemporaryProperties))
        {
            AuditTrails.Add(auditEntry.ToAuditTrail());
        }

        return trailEntries.Where(e => e.HasTemporaryProperties).ToList();
    }

    // The shadow audit columns OnModelCreating declares for every ISystemAuditable entity, which the trail row
    // already records via UserId/DateTime. Do not add Created/CreatedBy/LastModified/LastModifiedBy: WorkItem has
    // real properties by those names, synced from Azure DevOps. The IsShadowProperty() check keeps them apart too.
    private static readonly HashSet<string> _systemAuditPropertyNames =
    [
        "SystemCreated", "SystemCreatedBy", "SystemLastModified", "SystemLastModifiedBy"
    ];

    // ISoftDelete's bookkeeping, removed from the payload only after the trail type is decided.
    private static readonly string[] _softDeletePropertyNames =
    [
        nameof(ISoftDelete.IsDeleted), nameof(ISoftDelete.Deleted), nameof(ISoftDelete.DeletedBy)
    ];

    private static bool IsSystemAuditProperty(Microsoft.EntityFrameworkCore.Metadata.IProperty property) =>
        property.IsShadowProperty() && _systemAuditPropertyNames.Contains(property.Name);

    private static Dictionary<string, object?> GetOwnedEntityValues(EntityEntry ownedEntry, bool isCurrentValue)
    {
        var values = new Dictionary<string, object?>();
        foreach (var property in ownedEntry.Properties)
        {
            // Skip primary keys and foreign keys for owned entities
            if (!property.Metadata.IsPrimaryKey() && !property.Metadata.IsForeignKey()
                && AuditTrailValues.TryGet(property, isCurrentValue, out var value))
            {
                values[property.Metadata.Name] = value;
            }
        }
        return values;
    }

    private static Dictionary<string, object?> GetComplexPropertyValues(ComplexPropertyEntry complexProperty, bool isCurrentValue)
    {
        var values = new Dictionary<string, object?>();
        foreach (var property in complexProperty.Properties)
        {
            if (AuditTrailValues.TryGet(property, isCurrentValue, out var value))
                values[property.Metadata.Name] = value;
        }
        return values;
    }

    private Task HandleAuditingAfterSaveChangesAsync(List<AuditTrail> trailEntries, CancellationToken cancellationToken = new())
    {
        if (trailEntries == null || trailEntries.Count == 0)
        {
            return Task.CompletedTask;
        }

        foreach (var entry in trailEntries)
        {
            foreach (var prop in entry.TemporaryProperties)
            {
                if (prop.Metadata.IsPrimaryKey())
                {
                    entry.KeyValues[prop.Metadata.Name] = prop.CurrentValue;
                }
                else if (AuditTrailValues.TryGet(prop, current: true, out var value))
                {
                    entry.NewValues[prop.Metadata.Name] = value;
                }
            }

            AuditTrails.Add(entry.ToAuditTrail());
        }

        return SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Moves the status transitions appended by <c>ApplyStatus</c> into the change tracker.
    /// </summary>
    /// <remarks>
    /// Do not map the history as a navigation: one <c>StatusTransitions</c> table serves every owner type, so a
    /// per-aggregate foreign key would put several constraints on the same <c>RecordId</c> column and no row
    /// could satisfy them all. Without this step nothing writes the rows — EF never sees the aggregate's list.
    /// Domain tests read that list and pass either way; <c>StatusHistoryPersistenceTests</c> covers this.
    /// <para>
    /// Runs before the save so the transitions commit in the same transaction as the status column they
    /// describe, and drains the aggregate so a second save cannot insert them twice.
    /// </para>
    /// </remarks>
    private void CollectStatusTransitions()
    {
        var tracked = ChangeTracker.Entries<StatusTrackedEntity>()
            .Select(e => e.Entity)
            .Where(e => e.StatusTransitions.Count > 0)
            .ToArray();

        foreach (var entity in tracked)
        {
            Set<StatusTransition>().AddRange(entity.DrainStatusTransitions());
        }
    }

    private void ExecutePostPersistenceActions()
    {
        var entitiesWithActions = TrackedAndDeletedEntities()
            .Where(e => e.PostPersistenceActions.Count > 0)
            .ToArray();

        foreach (var entity in entitiesWithActions)
        {
            entity.ExecutePostPersistenceActions();
        }
    }

    /// <summary>
    /// Drains the domain events raised on tracked aggregates and routes each by its classification
    /// (see <see cref="DurableEventRoutes"/>):
    /// <list type="bullet">
    /// <item>
    /// <b>Durable</b> events are published through the enrolled Wolverine EF Core outbox, which stages
    /// their envelope rows into <em>this</em> change tracker. The caller commits them with a second
    /// <c>base.SaveChangesAsync</c> and then flushes the outbox for post-commit background delivery.
    /// </item>
    /// <item>
    /// <b>Inline</b> events are returned to the caller to be dispatched synchronously AFTER the commit via
    /// <see cref="IEventPublisher.PublishAsync"/>, preserving the read-your-writes contract the
    /// cross-domain replication projections rely on.
    /// </item>
    /// </list>
    /// Events are cleared from the aggregates as they are drained, so a re-entrant save (e.g. the audit
    /// temp-property pass) does not re-raise them.
    /// </summary>
    /// <returns>
    /// The inline events (in raise order) for the caller to dispatch after the commit, and whether any
    /// durable event was enrolled in the outbox this pass (so the caller knows whether to flush), and whether
    /// any activity log entries were staged into this change tracker.
    /// </returns>
    private async Task<(List<IEvent> InlineEvents, bool EnrolledDurableEvents, bool EnrolledActivityLogs)> EnlistDomainEvents()
    {
        // Each entity's events are drained in the order they were raised and numbered in that order below, so
        // one aggregate's history reads back the way it happened. Between entities there is no such order:
        // ChangeTracker.Entries is in EF's own tracking order. A record's Activity section can span aggregates,
        // so two entries from one save that tie on Timestamp show there in tracking order, not raise order;
        // fixing that needs the order captured where events are raised.
        var entitiesWithEvents = TrackedAndDeletedEntities()
            .Where(e => e.DomainEvents.Count > 0)
            .ToArray();

        _deletedEntities.Clear();

        var inlineEvents = new List<IEvent>();
        var enrolledDurable = false;
        var enrolledActivity = false;

        // Resolved once per drain rather than per event, so every event raised by one save shares a
        // correlation id — one save is one chain of consequences. Never throws or blocks on there being a
        // signed-in user: CorrelationId falls back to the ambient trace id, then to a new Guid.
        var correlationId = _requestCorrelationIdProvider.CorrelationId;
        var clientId = _currentUser.ClientId;

        foreach (var entity in entitiesWithEvents)
        {
            var domainEvents = entity.DomainEvents.ToArray();
            entity.ClearDomainEvents();
            foreach (var domainEvent in domainEvents)
            {
                // Auto-capture into ActivityLogs table
                var activityLog = ActivityLogEntryFactory.CreateActivityLogEntry(domainEvent, entity, _activityOrdinal++, correlationId, clientId);
                Set<ActivityLogEntry>().Add(activityLog);
                enrolledActivity = true;

                // Recorded, never delivered: a baseline ships the whole record, which no consumer may receive.
                if (domainEvent is IBaselineEvent)
                {
                    continue;
                }

                // The activity entry rolls back with the preflight's transaction; a delivered event would not,
                // because its handlers commit on their own connection.
                if (_holdEventsBack)
                {
                    continue;
                }

                if (DurableEventRoutes.IsDurable(domainEvent))
                {
                    // Enroll THIS DbContext instance (not the outbox's own scoped context) exactly once, so the
                    // envelope rows land in this change tracker and are committed by the caller's second save.
                    if (!enrolledDurable)
                    {
                        _outbox.Enroll(this);
                        enrolledDurable = true;
                    }

                    // PublishAsync on an enrolled outbox routes the message and persists its OutgoingMessage
                    // envelope into the change tracker (it does NOT save); base.SaveChangesAsync commits it.
                    // Pass DeliveryOptions carrying the correlation id so it is stamped onto the outbox envelope.
                    var deliveryOptions = new DeliveryOptions { CorrelationId = correlationId };
                    await _outbox.PublishAsync(domainEvent, deliveryOptions);
                }
                else
                {
                    inlineEvents.Add(domainEvent);
                }
            }
        }

        return (inlineEvents, enrolledDurable, enrolledActivity);
    }

    private IEnumerable<IEntity> TrackedAndDeletedEntities() =>
        ChangeTracker.Entries<IEntity>()
            .Select(e => e.Entity)
            .Concat(_deletedEntities)
            .Distinct<IEntity>(ReferenceEqualityComparer.Instance);
}
