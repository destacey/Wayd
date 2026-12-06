using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using NodaTime;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Work.Application.WorkItems.Commands;
using Wayd.Work.Domain.Models;
using Wayd.Work.IntegrationTests.Infrastructure;

namespace Wayd.Work.IntegrationTests.Sut;

/// <summary>
/// Runs against real SQL Server because the handler uses a set-based <c>ExecuteUpdate</c> whose
/// predicate reaches through the <c>ExtendedProps</c> reference navigation. Whether EF can
/// translate that is exactly the risk, and no in-memory fake can answer it — the fakes execute
/// LINQ against lists, so a query that fails to translate in production passes there.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class RepointWorkItemAttributionCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private const string AssignedExternalId = "6f2a0c94-e5b8-4d17-9a63-2c8e1b74f052";
    private const string OtherExternalId = "8d1e5c70-3a84-4b29-9f61-2c7e0a53d918";
    private const string OrganizationId = "3c9b7e21-5d04-4a8f-b6e2-91f0c4d7a385";

    private static readonly Instant _now = Instant.FromUtc(2026, 12, 1, 9, 0, 0);
    private static readonly RepointWorkItemAttributionCommand _repointAssigned = new(Connector.AzureDevOps, AssignedExternalId);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    private RepointWorkItemAttributionCommandHandler CreateHandler(WaydDbContextAccessor accessor) =>
        new(accessor.Context, Mock.Of<ILogger<RepointWorkItemAttributionCommandHandler>>());

    [Fact]
    public async Task Handle_RepointsItemsCarryingTheMappedIdentity()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var seeded = await WorkItemSeeder.Seed(_fixture, AssignedExternalId, OtherExternalId, ct);
        await SeedMapping(SystemScope(), seeded.EmployeeId, ct);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = CreateHandler(accessor);

        // Act
        var result = await handler.Handle(_repointAssigned, ct);

        // Assert
        result.IsSuccess.Should().BeTrue();

        var matched = await LoadWorkItem(seeded.MatchingWorkItemId, ct);
        // All three, not just the assignee: a mapping repairs the whole record. Reporting on
        // "created by" would stay wrong otherwise, with the data to fix it sitting right there.
        matched.AssignedToId.Should().Be(seeded.EmployeeId);
        matched.CreatedById.Should().Be(seeded.EmployeeId);
        matched.LastModifiedById.Should().Be(seeded.EmployeeId);
    }

    [Fact]
    public async Task Handle_RepointsTheAssigneeInWorkItemHistory()
    {
        // Arrange — one history period per seeded item, each assigned to its item's identity
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var seeded = await WorkItemSeeder.Seed(_fixture, AssignedExternalId, OtherExternalId, ct);
        await SeedMapping(SystemScope(), seeded.EmployeeId, ct);

        await using (var seed = new WaydDbContextAccessor(_fixture))
        {
            await seed.Context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO [Work].[WorkItemStateHistory]
                    ([WorkItemId], [WorkspaceId], [Revision], [ValidFrom], [StatusName], [WorkTypeName], [AssignedToExternalId])
                SELECT w.[Id], w.[WorkspaceId], 1, SYSUTCDATETIME(), 'Seed Status', 'Seed Type', e.[AssignedToExternalId]
                FROM [Work].[WorkItems] w
                JOIN [Work].[WorkItemsExtended] e ON e.[Id] = w.[Id];
                """,
                ct);
        }

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = CreateHandler(accessor);

        // Act
        var result = await handler.Handle(_repointAssigned, ct);

        // Assert
        result.IsSuccess.Should().BeTrue();

        await using var verify = new WaydDbContextAccessor(_fixture);
        var periods = await verify.Context.WorkItemStateHistory.AsNoTracking().ToDictionaryAsync(h => h.WorkItemId, ct);
        periods[seeded.MatchingWorkItemId].AssignedToId.Should().Be(seeded.EmployeeId);
        periods[seeded.OtherWorkItemId].AssignedToId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_LeavesItemsCarryingADifferentIdentityAlone()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var seeded = await WorkItemSeeder.Seed(_fixture, AssignedExternalId, OtherExternalId, ct);
        await SeedMapping(SystemScope(), seeded.EmployeeId, ct);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = CreateHandler(accessor);

        // Act
        await handler.Handle(_repointAssigned, ct);

        // Assert
        var other = await LoadWorkItem(seeded.OtherWorkItemId, ct);
        other.AssignedToId.Should().BeNull();
        other.CreatedById.Should().BeNull();
        other.LastModifiedById.Should().BeNull();
    }

    // What an admin means by ignoring an identity that had been matched to the wrong person.
    [Fact]
    public async Task Handle_ClearsTheAttribution_WhenTheMappingNamesNoEmployee()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var seeded = await WorkItemSeeder.Seed(_fixture, AssignedExternalId, OtherExternalId, ct);
        var mappingId = await SeedMapping(SystemScope(), seeded.EmployeeId, ct);
        await RepointOnce(ct);

        await ChangeMapping(mappingId, m => m.Ignore(EventActor.System, _now), ct);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = CreateHandler(accessor);

        // Act
        var result = await handler.Handle(_repointAssigned, ct);

        // Assert
        result.IsSuccess.Should().BeTrue();

        var matched = await LoadWorkItem(seeded.MatchingWorkItemId, ct);
        matched.AssignedToId.Should().BeNull();
        matched.CreatedById.Should().BeNull();
        matched.LastModifiedById.Should().BeNull();
    }

    // An admin maps the identity to one person, then corrects it to another before the first
    // repoint runs. The first repoint, run late, out of order or as a retry, must apply the correction.
    [Fact]
    public async Task Handle_AppliesTheMappingAsItStandsWhenItRuns()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var seeded = await WorkItemSeeder.Seed(_fixture, AssignedExternalId, OtherExternalId, ct);
        var correctedEmployeeId = await SeedEmployee(ct);
        var mappingId = await SeedMapping(SystemScope(), seeded.EmployeeId, ct);

        var queuedForFirstDecision = new RepointWorkItemAttributionCommand(Connector.AzureDevOps, AssignedExternalId);
        await ChangeMapping(
            mappingId,
            m => m.MapToEmployee(correctedEmployeeId, EventActor.System, _now).IsSuccess.Should().BeTrue(),
            ct);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = CreateHandler(accessor);

        // Act
        var result = await handler.Handle(queuedForFirstDecision, ct);

        // Assert
        result.IsSuccess.Should().BeTrue();

        var matched = await LoadWorkItem(seeded.MatchingWorkItemId, ct);
        matched.AssignedToId.Should().Be(correctedEmployeeId);
        matched.CreatedById.Should().Be(correctedEmployeeId);
        matched.LastModifiedById.Should().Be(correctedEmployeeId);
    }

    // Before a sync merges them, a connection that has not learned its system holds its own mapping of a person
    // beside the system's. Both reach the same work items, so the repoint resolves them as the merge will.
    [Fact]
    public async Task Handle_AppliesTheMappingAMergeWouldKeep_WhenTheIdentityHasSeveral()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var seeded = await WorkItemSeeder.Seed(_fixture, AssignedExternalId, OtherExternalId, ct);
        var decidedEmployeeId = await SeedEmployee(ct);

        await SeedMapping(new ExternalIdentityScope(Connector.AzureDevOps, null, Guid.CreateVersion7()), seeded.EmployeeId, ct);
        var decidedMappingId = await SeedMapping(SystemScope(), seeded.EmployeeId, ct);
        await ChangeMapping(
            decidedMappingId,
            m => m.MapToEmployee(decidedEmployeeId, EventActor.System, _now).IsSuccess.Should().BeTrue(),
            ct);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = CreateHandler(accessor);

        // Act
        var result = await handler.Handle(_repointAssigned, ct);

        // Assert — an admin's decision is kept over an automatic match
        result.IsSuccess.Should().BeTrue();

        var matched = await LoadWorkItem(seeded.MatchingWorkItemId, ct);
        matched.AssignedToId.Should().Be(decidedEmployeeId);
    }

    // With no mapping there is no decision to apply, which is not a decision to clear.
    [Fact]
    public async Task Handle_ChangesNothing_WhenTheIdentityHasNoMapping()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var seeded = await WorkItemSeeder.Seed(_fixture, AssignedExternalId, OtherExternalId, ct);
        var mappingId = await SeedMapping(SystemScope(), seeded.EmployeeId, ct);
        await RepointOnce(ct);

        await using (var context = _fixture.CreateContext())
        {
            context.ExternalIdentityMappings.Remove(
                await context.ExternalIdentityMappings.SingleAsync(m => m.Id == mappingId, ct));
            await context.SaveChangesAsync(ct);
        }

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = CreateHandler(accessor);

        // Act
        var result = await handler.Handle(_repointAssigned, ct);

        // Assert
        result.IsSuccess.Should().BeTrue();

        var matched = await LoadWorkItem(seeded.MatchingWorkItemId, ct);
        matched.AssignedToId.Should().Be(seeded.EmployeeId);
        matched.CreatedById.Should().Be(seeded.EmployeeId);
        matched.LastModifiedById.Should().Be(seeded.EmployeeId);
    }

    [Fact]
    public async Task Handle_FailsWhenNoExternalIdentityIsGiven()
    {
        // Arrange
        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = CreateHandler(accessor);

        // Act
        var result = await handler.Handle(
            new RepointWorkItemAttributionCommand(Connector.AzureDevOps, "   "),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    /// <summary>A scope keyed by the seeded organization, as a connection that knows its system reads mappings.</summary>
    private static ExternalIdentityScope SystemScope() =>
        new(Connector.AzureDevOps, OrganizationId, Guid.CreateVersion7());

    /// <summary>Records the identity the matching work item carries as matched to <paramref name="employeeId"/>.</summary>
    private async Task<Guid> SeedMapping(ExternalIdentityScope scope, Guid employeeId, CancellationToken cancellationToken)
    {
        var mapping = ExternalIdentityMapping.CreateAutoMatched(
            scope, AssignedExternalId, "avery.chen@acme.example", "Avery Chen", null, employeeId, EventActor.System, _now);

        await using var context = _fixture.CreateContext();
        context.ExternalIdentityMappings.Add(mapping);
        await context.SaveChangesAsync(cancellationToken);

        return mapping.Id;
    }

    /// <summary>Applies an admin decision to a mapping, as the identity mapping endpoint does.</summary>
    private async Task ChangeMapping(Guid mappingId, Action<ExternalIdentityMapping> decide, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        var mapping = await context.ExternalIdentityMappings.SingleAsync(m => m.Id == mappingId, cancellationToken);
        decide(mapping);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Runs the repoint of the matching item's identity once, so the item carries its mapping's employee.</summary>
    private async Task RepointOnce(CancellationToken cancellationToken)
    {
        await using var accessor = new WaydDbContextAccessor(_fixture);
        var result = await CreateHandler(accessor).Handle(_repointAssigned, cancellationToken);
        result.IsSuccess.Should().BeTrue();
    }

    /// <summary>Adds a second employee, for a decision that moves the identity to someone else.</summary>
    private async Task<Guid> SeedEmployee(CancellationToken cancellationToken)
    {
        var employeeId = Guid.CreateVersion7();

        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO [Organization].[Employees]
                ([Id], [FirstName], [LastName], [EmployeeNumber], [Email], [IsActive], [IsDeleted],
                 [SystemCreated], [SystemLastModified])
            VALUES ({0}, 'Blake', 'Okafor', 'E-5102', 'blake.okafor@acme.example', 1, 0,
                    SYSUTCDATETIME(), SYSUTCDATETIME());
            """,
            [employeeId], cancellationToken);

        return employeeId;
    }

    /// <summary>Reads a work item through a fresh context, so the set-based update is what the test sees.</summary>
    private async Task<WorkItem> LoadWorkItem(Guid workItemId, CancellationToken cancellationToken)
    {
        await using var verify = new WaydDbContextAccessor(_fixture);
        return await verify.Context.WorkItems
            .AsNoTracking()
            .FirstAsync(w => w.Id == workItemId, cancellationToken);
    }
}
