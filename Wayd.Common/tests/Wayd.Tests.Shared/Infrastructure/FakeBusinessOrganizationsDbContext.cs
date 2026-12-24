using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Tests.Shared.Infrastructure;

/// <summary>An in-memory <see cref="IBusinessOrganizationsDbContext"/> for the business organization handlers.</summary>
/// <remarks>
/// Organizations and ownerships carry their periods in memory, so a query that forgets its <c>.Include</c> still passes
/// here. Only an integration test catches that.
/// </remarks>
public sealed class FakeBusinessOrganizationsDbContext : IBusinessOrganizationsDbContext
{
    private readonly List<BusinessOrganization> _organizations = [];
    private readonly List<BusinessOrganizationLevelLabel> _labels = [];
    private readonly List<RecordOwnership> _ownerships = [];
    private int _reads;

    public DbSet<BusinessOrganization> BusinessOrganizations
    {
        get
        {
            _reads++;
            return _organizations.AsDbSet();
        }
    }

    public DbSet<BusinessOrganizationLevelLabel> BusinessOrganizationLevelLabels => _labels.AsDbSet();

    public DbSet<RecordOwnership> RecordOwnerships => _ownerships.AsDbSet();

    /// <summary>The number of times <see cref="SaveChangesAsync"/> has been called, including saves that threw.</summary>
    public int SaveChangesCallCount { get; private set; }

    /// <summary>
    /// Whether the organizations were read before the last tree change took its lock, which would check the change
    /// against a tree another change may since have saved over.
    /// </summary>
    public bool ReadBeforeTreeChange { get; private set; }

    /// <summary>The number of tree changes committed, so a test can tell a saved change from a rolled-back one.</summary>
    public int CommitCallCount { get; private set; }

    /// <summary>When set, the next save throws it, as a collision with another change would.</summary>
    public Exception? NextSaveThrows { get; set; }

    public void AddOrganizations(params IEnumerable<BusinessOrganization> organizations) => _organizations.AddRange(organizations);

    public void AddOwnerships(params IEnumerable<RecordOwnership> ownerships) => _ownerships.AddRange(ownerships);

    public void AddLevelLabels(params IEnumerable<BusinessOrganizationLevelLabel> labels) => _labels.AddRange(labels);

    public Task<IUnitOfWork> BeginBusinessOrganizationTreeChange(CancellationToken cancellationToken)
    {
        ReadBeforeTreeChange = _reads > 0;
        return Task.FromResult<IUnitOfWork>(new FakeUnitOfWork(this));
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        SaveChangesCallCount++;

        if (NextSaveThrows is { } exception)
        {
            NextSaveThrows = null;
            throw exception;
        }

        return Task.FromResult(0);
    }

    private sealed class FakeUnitOfWork(FakeBusinessOrganizationsDbContext context) : IUnitOfWork
    {
        public Task CommitAsync(CancellationToken cancellationToken)
        {
            context.CommitCallCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
