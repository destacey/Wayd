using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Work.Application.WorkItems.Commands;

namespace Wayd.Work.IntegrationTests.Infrastructure;

/// <summary>
/// Stages an admin's identity mapping decision in the middle of a sync, where the two race in production: the
/// decision is committed on a connection of its own while the sync's context is about to save.
/// </summary>
public static class IdentityDecisionRace
{
    /// <summary>
    /// Runs <paramref name="interleave"/> once, just before the first save of <paramref name="context"/> that
    /// writes an entity of type <typeparamref name="TEntity"/> in <paramref name="state"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="DbContext.SavingChanges"/> is synchronous, so the work runs on the thread pool and is waited on
    /// there. It must not write rows the saving context's transaction has already written, such as periods a
    /// rebuild has deleted: it would wait on that transaction while the transaction waits on it.
    /// </remarks>
    public static void BeforeSaving<TEntity>(WaydDbContext context, EntityState state, Func<Task> interleave)
        where TEntity : class
    {
        var done = false;
        context.SavingChanges += (_, _) =>
        {
            if (done || !context.ChangeTracker.Entries<TEntity>().Any(e => e.State == state))
                return;

            done = true;
            Task.Run(interleave).GetAwaiter().GetResult();
        };
    }

    /// <summary>
    /// Runs <paramref name="interleave"/> before every save of <paramref name="context"/> that writes an entity of
    /// type <typeparamref name="TEntity"/> in <paramref name="state"/>, passing how many times it has run before.
    /// </summary>
    /// <remarks>As <see cref="BeforeSaving{TEntity}"/>, for a race that keeps being lost.</remarks>
    public static void BeforeEverySave<TEntity>(WaydDbContext context, EntityState state, Func<int, Task> interleave)
        where TEntity : class
    {
        var runs = 0;
        context.SavingChanges += (_, _) =>
        {
            if (!context.ChangeTracker.Entries<TEntity>().Any(e => e.State == state))
                return;

            var run = runs++;
            Task.Run(() => interleave(run)).GetAwaiter().GetResult();
        };
    }

    /// <summary>
    /// Gives a workspace seeded through SQL the Azure DevOps connector: only a connector's identities have mappings,
    /// so the history it reads resolves people only then.
    /// </summary>
    public static async Task NameConnector(SqlServerDbContextFixture fixture, Guid workspaceId, CancellationToken ct)
    {
        await using var context = fixture.CreateContext();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Work].[Workspaces] SET [Connector] = 'AzureDevOps' WHERE [Id] = {workspaceId};", ct);
    }

    /// <summary>Adds an employee, returning its id.</summary>
    public static async Task<Guid> SeedEmployee(SqlServerDbContextFixture fixture, string firstName, string lastName, string employeeNumber, CancellationToken ct)
    {
        var employeeId = Guid.CreateVersion7();

        await using var context = fixture.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO [Organization].[Employees]
                ([Id], [FirstName], [LastName], [EmployeeNumber], [Email], [IsActive], [IsDeleted],
                 [SystemCreated], [SystemLastModified])
            VALUES ({0}, {1}, {2}, {3}, {4}, 1, 0, SYSUTCDATETIME(), SYSUTCDATETIME());
            """,
            [employeeId, firstName, lastName, employeeNumber, $"{firstName}.{lastName}@acme.example".ToLowerInvariant()], ct);

        return employeeId;
    }

    /// <summary>Records <paramref name="externalId"/> as automatically matched to <paramref name="employeeId"/>.</summary>
    public static async Task<Guid> SeedAutoMatched(SqlServerDbContextFixture fixture, ExternalIdentityScope scope, string externalId, Guid employeeId, Instant now, CancellationToken ct)
    {
        var mapping = ExternalIdentityMapping.CreateAutoMatched(scope, externalId, null, "Avery Chen", null, employeeId, EventActor.System, now);

        await using var context = fixture.CreateContext();
        context.ExternalIdentityMappings.Add(mapping);
        await context.SaveChangesAsync(ct);

        return mapping.Id;
    }

    /// <summary>Maps the identity to <paramref name="employeeId"/>, as the identity mapping endpoint does.</summary>
    public static async Task Decide(SqlServerDbContextFixture fixture, Guid mappingId, Guid employeeId, Instant now, CancellationToken ct)
    {
        await using var context = fixture.CreateContext();
        var mapping = await context.ExternalIdentityMappings.SingleAsync(m => m.Id == mappingId, ct);
        mapping.MapToEmployee(employeeId, EventActor.System, now).IsSuccess.Should().BeTrue();
        await context.SaveChangesAsync(ct);
    }

    /// <summary>Runs the repoint job the decision queues, which can finish before a sync that started earlier.</summary>
    public static async Task Repoint(SqlServerDbContextFixture fixture, string externalId, CancellationToken ct)
    {
        await using var context = fixture.CreateContext();
        var handler = new RepointWorkItemAttributionCommandHandler(context, NullLogger<RepointWorkItemAttributionCommandHandler>.Instance);
        var result = await handler.Handle(new RepointWorkItemAttributionCommand(Connector.AzureDevOps, externalId), ct);
        result.IsSuccess.Should().BeTrue();
    }
}
