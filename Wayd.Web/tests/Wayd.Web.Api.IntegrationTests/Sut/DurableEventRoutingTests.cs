using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Domain.Events.Planning.Iterations;
using Wayd.Common.Domain.Events.ProjectPortfolioManagement;
using Wayd.Common.Domain.Events.StatusWorkflows;
using Wayd.Common.Domain.Events.StrategicManagement;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Organization.Application.Teams.Commands;
using Wayd.Planning.Application.Persistence;
using Wayd.Planning.Application.PlanningTeams.EventHandlers;
using Wayd.Planning.Domain.Models;
using Wayd.ProductManagement.Application;
using Wayd.ProjectPortfolioManagement.Application;
using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Infrastructure.Messaging;
using Wayd.Web.Api.IntegrationTests.Infrastructure;
using Wayd.Work.Application.Persistence;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Persistence.Durability;
using Wolverine.Persistence.Durability.DeadLetterManagement;
using Wolverine.Runtime;
using Wolverine.Runtime.Routing;

using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// Selective async event routing. The <c>Project*</c> → <c>WorkProject</c> replication family is routed
/// durably (see <c>DurableEventRoutes</c>): its handler is enlisted in the Wolverine EF Core outbox,
/// committed atomically with the entity change, and delivered on a background thread AFTER the originating
/// command returns — the opposite of the inline replication contract that <c>CrossDomainReplicationTests</c>
/// pins.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class DurableEventRoutingTests(WaydSqlServerApiFactory factory)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 1, 15, 9, 30, 0);

    private readonly WaydSqlServerApiFactory _factory = factory;

    [Fact]
    public async Task CreateProject_ReplicatesToWorkProject_AsynchronouslyAfterCommandReturns()
    {
        // Arrange — seed the two prerequisites CreateProjectCommand needs (an active ExpenditureCategory and
        // a Portfolio), directly through the real DbContext. Neither raises a durable event.
        var ct = TestContext.Current.CancellationToken;

        var (expenditureCategoryId, portfolioId) = await SeedProjectPrerequisites(ct);

        var key = $"P{Guid.NewGuid():N}"[..8].ToUpperInvariant();
        Guid projectId;

        using (var dispatchScope = _factory.Services.CreateScope())
        {
            var dispatcher = dispatchScope.ServiceProvider.GetRequiredService<IDispatcher>();

            // Act — CreateProjectCommand raises ProjectCreatedEvent (durable). Its WorkProject projection is
            // NOT written inline; the envelope is committed with the Project and delivered in the background.
            var result = await dispatcher.Send(
                new CreateProjectCommand(
                    Name: "Durable Routing Project",
                    Description: "Exercises async Project → WorkProject replication.",
                    BusinessCase: null,
                    ExpectedBenefits: null,
                    Key: new ProjectKey(key),
                    ExpenditureCategoryId: expenditureCategoryId,
                    DateRange: null,
                    PortfolioId: portfolioId,
                    ProgramId: null,
                    ProjectLifecycleId: null,
                    SponsorIds: null,
                    OwnerIds: null,
                    ManagerIds: null,
                    MemberIds: null,
                    StrategicThemeIds: null),
                ct);

            Assert.True(result.IsSuccess, result.IsFailure ? result.Error : null);
            projectId = result.Value.Id;
        }

        // Assert — the projection arrives eventually (background delivery), not synchronously. We only assert
        // eventual arrival: asserting its ABSENCE right after the command returns would be an inherent race
        // (the background agent can be quick), so the meaningful, non-flaky guarantee is that it does land.
        var replicated = await WaitForWorkProject(projectId, TimeSpan.FromSeconds(30), ct);
        Assert.True(replicated, "WorkProject projection should be delivered asynchronously after CreateProject returns");

        // No audit-attribution assertion here on purpose: replication projections (WorkProject et al.)
        // deliberately do not implement ISystemAuditable, so a durable delivery writes no audit columns.
        // System-actor attribution for auditable writes from an HTTP-less scope is pinned by
        // HangfireIdentityPropagationTests.Dispatch_FromScopeWithoutUser_StampsSystemActorOnAuditColumns,
        // which exercises the same CurrentUser/BaseDbContext path a durable handler scope uses.
    }

    [Fact]
    public async Task DurableEvents_FromSeveralSavesOfOneContext_AreAllDelivered()
    {
        // Arrange — one scope, so one context and one scoped outbox, as an import run has. Each save commits and
        // flushes the outbox; Wolverine's default sends only the first flush and drops the envelopes of later ones.
        var ct = TestContext.Current.CancellationToken;

        var (expenditureCategoryId, portfolioId) = await SeedProjectPrerequisites(ct);
        List<Guid> projectIds = [];

        using (var scope = _factory.Services.CreateScope())
        {
            var ppm = scope.ServiceProvider.GetRequiredService<IProjectPortfolioManagementDbContext>();
            var portfolio = await ppm.Portfolios.FirstAsync(p => p.Id == portfolioId, ct);

            // Act — three projects, each in its own save, each raising ProjectCreatedEvent (durable).
            for (var i = 0; i < 3; i++)
            {
                var key = $"M{Guid.NewGuid():N}"[..8].ToUpperInvariant();
                var created = portfolio.CreateProject(
                    $"Multi Save Project {i}", "Exercises several flushes of one outbox.", new ProjectKey(key),
                    expenditureCategoryId, dateRange: null, programId: null, businessCase: null, expectedBenefits: null,
                    roles: null, strategicThemes: null, Now, PpmActor.System);
                Assert.True(created.IsSuccess, created.IsFailure ? created.Error : null);

                await ppm.SaveChangesAsync(ct);
                projectIds.Add(created.Value.Id);
            }
        }

        // Assert — every save's event reaches its handler, not only the first.
        foreach (var projectId in projectIds)
        {
            var replicated = await WaitForWorkProject(projectId, TimeSpan.FromSeconds(30), ct);
            Assert.True(replicated, $"WorkProject {projectId} should be delivered, whichever save of the context raised it");
        }
    }

    [Fact]
    public async Task DurableEvent_FromASaveThatRolledBack_IsNotDeliveredByTheContextsNextSave()
    {
        // Arrange — one scope, so the rolled-back save and the one after it share the outbox
        var ct = TestContext.Current.CancellationToken;

        var (expenditureCategoryId, portfolioId) = await SeedProjectPrerequisites(ct);
        Guid rolledBackId;
        Guid committedId;

        using (var scope = _factory.Services.CreateScope())
        {
            var ppm = scope.ServiceProvider.GetRequiredService<IProjectPortfolioManagementDbContext>();
            var outbox = (MessageBus)scope.ServiceProvider.GetRequiredService<IDbContextOutbox>();
            var portfolio = await ppm.Portfolios.FirstAsync(p => p.Id == portfolioId, ct);

            // Act — a save inside a unit of work that is never committed, then an ordinary save
            await using (await ppm.BeginUnitOfWork(ct))
            {
                rolledBackId = CreateProject(portfolio, expenditureCategoryId, "Rolled Back Project");
                await ppm.SaveChangesAsync(ct);
            }

            Assert.Empty(outbox.Outstanding);

            committedId = CreateProject(portfolio, expenditureCategoryId, "Committed Project");
            await ppm.SaveChangesAsync(ct);
        }

        // Assert — the committed project's event arrives; the rolled-back one's, which would have gone out in the
        // same flush, does not
        Assert.True(await WaitForWorkProject(committedId, TimeSpan.FromSeconds(30), ct), "the committed save's event should be delivered");
        Assert.False(await WaitForWorkProject(rolledBackId, TimeSpan.FromSeconds(2), ct), "the rolled-back save's event should never be delivered");
    }

    private static Guid CreateProject(ProjectPortfolio portfolio, int expenditureCategoryId, string name)
    {
        var key = $"R{Guid.NewGuid():N}"[..8].ToUpperInvariant();
        var created = portfolio.CreateProject(
            name, "Exercises the outbox across a rollback.", new ProjectKey(key),
            expenditureCategoryId, dateRange: null, programId: null, businessCase: null, expectedBenefits: null,
            roles: null, strategicThemes: null, Now, PpmActor.System);
        Assert.True(created.IsSuccess, created.IsFailure ? created.Error : null);

        return created.Value.Id;
    }

    [Fact]
    public void DurableEventChains_HaveRetryThenDeadLetterPolicy_OtherChainsDoNot()
    {
        // Arrange — full host start so Wolverine has applied every IHandlerPolicy, including
        // DurableEventFailurePolicy, to the discovered handler chains. The HandlerGraph is on the concrete
        // WolverineRuntime (not the IWolverineRuntime interface), so resolve and cast.
        var runtime = (WolverineRuntime)_factory.Services.GetRequiredService<IWolverineRuntime>();

        // A representative event type from every durable family (see DurableEventRoutes). Each of these
        // chains must carry the scoped failure policy.
        Type[] durableEventTypes =
        [
            typeof(ProjectCreatedEvent),
            typeof(ProjectDeliverableStatusChangedEvent),
            typeof(StatusWorkflowSwitchedEvent),
            typeof(IterationCreatedEventV3),
            typeof(StrategicThemeCreatedEvent),
            typeof(IntegrationStateChangedEvent<Guid>),
            typeof(TeamCreatedEvent),
        ];

        // Act / Assert — every chain handling a durable event carries the failure policy: three
        // retry-with-cooldown slots (1s / 5s / 15s) plus a terminal dead-letter slot = four. An event with
        // several handlers has one chain per handler (MultipleHandlerBehavior.Separated), under the root.
        foreach (var durableEventType in durableEventTypes)
        {
            var root = runtime.Handlers.ChainFor(durableEventType);
            Assert.True(root is not null, $"No handler chain found for durable event {durableEventType.Name}");
            var chains = root!.ByEndpoint.Prepend(root).Where(c => c.Handlers.Count > 0).ToList();
            Assert.NotEmpty(chains);
            Assert.All(chains, chain =>
            {
                var rule = Assert.Single(chain.Failures);
                Assert.Equal(4, rule.Count()); // 3 cooldown attempts + MoveToErrorQueue
            });
        }

        // A non-durable chain (a regular command handler) keeps Wolverine's default — no explicit failure
        // rules — proving the policy is scoped to the durable event types, not applied globally.
        var controlChain = runtime.Handlers.ChainFor(typeof(CreateTeamCommand));
        Assert.NotNull(controlChain);
        Assert.Empty(controlChain!.Failures);
    }

    [Fact]
    public void DurableEventChains_RouteToDurableLocalQueues()
    {
        // Arrange — the outbox only persists envelopes destined for DURABLE endpoints. Without
        // UseDurableLocalQueues (WolverineConfiguration) the per-message-type local queues default to
        // BufferedInMemory and the "durable" events are never written to the envelope store at all — a
        // crash between commit and dispatch silently loses the event. This pins the queue mode so that
        // regression can't return silently (it is invisible to delivery-based tests: in-memory delivery
        // also "arrives eventually").
        var runtime = (WolverineRuntime)_factory.Services.GetRequiredService<IWolverineRuntime>();

        Type[] durableEventTypes =
        [
            typeof(ProjectCreatedEvent),
            typeof(IterationCreatedEventV3),
            typeof(StrategicThemeCreatedEvent),
            typeof(IntegrationStateChangedEvent<Guid>),
            typeof(TeamCreatedEvent),
        ];

        foreach (var durableEventType in durableEventTypes)
        {
            // Act — resolve the routes exactly the way a publish does.
            var routes = runtime.RoutingFor(durableEventType).Routes;

            // Assert
            Assert.NotEmpty(routes);
            foreach (var route in routes)
            {
                var messageRoute = Assert.IsType<MessageRoute>(route, exactMatch: false);
                Assert.True(
                    messageRoute.Sender.IsDurable,
                    $"{durableEventType.Name} routes to non-durable endpoint {messageRoute.Sender.Destination} — its envelopes would never be persisted");
            }
        }
    }

    [Fact]
    public async Task DurableEvent_WhoseHandlerFailsPersistently_LandsInDeadLetterStore()
    {
        // Arrange — a TeamDetailsUpdatedEvent for an existing PlanningTeam copy whose Name exceeds the copy's 128-char
        // column, so the replication handler's SaveChanges fails deterministically on every attempt (a
        // non-transient failure). Per DurableEventFailurePolicy the chain retries with cooldowns
        // (1s/5s/15s) and then dead-letters — this proves a real handler failure ends up in the durable
        // dead letter store, where the messaging dashboard (and replay) can see it. It is an update to a
        // seeded copy because a create builds the copy from the source team, which does not exist here.
        var ct = TestContext.Current.CancellationToken;

        var poisonedId = Guid.NewGuid();
        var copyKey = Random.Shared.Next(900_000, 999_999);
        using (var seedScope = _factory.Services.CreateScope())
        {
            var planning = seedScope.ServiceProvider.GetRequiredService<IPlanningDbContext>();
            planning.PlanningTeams.Add(new PlanningTeam(
                new TeamCreatedEvent(poisonedId, copyKey, new TeamCode($"D{copyKey}"), "Dead Letter Test", null,
                    TeamType.Team, new LocalDate(2026, 1, 1), null, true, EventActor.System, Now),
                Now));
            await planning.SaveChangesAsync(ct);
        }

        var poisonedEvent = new TeamDetailsUpdatedEvent(
            id: poisonedId,
            key: copyKey,
            code: new TeamCode("DLQTEST"),
            name: new string('x', 200),
            description: "Poisoned event for the failure-to-dead-letter pipeline test.",
            previous: new TeamDetails(new TeamCode($"D{copyKey}"), "Dead Letter Test", null),
            EventActor.System,
            timestamp: Now.Plus(Duration.FromMinutes(1)));

        using (var scope = _factory.Services.CreateScope())
        {
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

            // Act — publish through Wolverine so the envelope takes the real durable local queue path.
            await bus.PublishAsync(poisonedEvent);
        }

        // Assert — the envelope lands in the dead letter store after the retry schedule (~21s of
        // cooldowns), so poll generously. Query by the poisoned envelope's message type and match on Id.
        var store = _factory.Services.GetRequiredService<IMessageStore>();
        DeadLetterEnvelope? deadLetter = null;
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(90);
        while (DateTime.UtcNow < deadline)
        {
            var results = await store.DeadLetters.QueryAsync(
                new DeadLetterEnvelopeQuery { MessageType = typeof(TeamDetailsUpdatedEvent).FullName },
                ct);
            // The dead letter store is shared with every other class in this collection, so match strictly on
            // the poisoned id in the serialized body. A null-body envelope is NOT assumed to be ours: another
            // test's TeamDetailsUpdatedEvent failure would otherwise satisfy this and pass the assertions below.
            deadLetter = results.Envelopes.FirstOrDefault(e =>
                e.Envelope.Data is not null
                && System.Text.Encoding.UTF8.GetString(e.Envelope.Data).Contains(poisonedId.ToString(), StringComparison.OrdinalIgnoreCase));
            if (deadLetter is not null)
            {
                break;
            }

            await Task.Delay(1000, ct);
        }

        Assert.True(deadLetter is not null, "Poisoned TeamDetailsUpdatedEvent should have been moved to the durable dead letter store after exhausting retries");
        Assert.False(deadLetter!.Replayable);
        Assert.NotNull(deadLetter.ExceptionType);

        // Cleanup — discard so the poisoned envelope can't bleed into other assertions on this store.
        await store.DeadLetters.DiscardAsync(new DeadLetterEnvelopeQuery([deadLetter.Id]), ct);
    }

    [Fact]
    public async Task DurableEvent_WhoseHandlerFailsInOneModule_StillReachesTheOtherModules()
    {
        // Arrange — a team with all four copies, then the Work, PPM and Product copies removed. A rename too long
        // for any copy's 128-char column then fails only where a copy is left to rename (Planning); the other
        // modules' handlers rebuild their copies from the source team instead.
        var ct = TestContext.Current.CancellationToken;
        var code = $"I{Guid.NewGuid():N}"[..8].ToUpperInvariant();
        var sourceName = $"Isolation Team {code}";

        Guid teamId;
        int teamKey;
        using (var scope = _factory.Services.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IDispatcher>().Send(
                new CreateTeamCommand(sourceName, new TeamCode(code), null, new LocalDate(2026, 1, 15)), ct);
            Assert.True(result.IsSuccess, result.IsFailure ? result.Error : null);
            (teamId, teamKey) = (result.Value.Id, result.Value.Key);
        }

        Assert.True(await WaitFor(sp => AllTeamCopiesExist(sp, teamId, ct), TimeSpan.FromSeconds(30), ct),
            "every copy should exist before the change under test is made");

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            await sp.GetRequiredService<IWorkDbContext>().WorkTeams.Where(t => t.Id == teamId).ExecuteDeleteAsync(ct);
            await sp.GetRequiredService<IProjectPortfolioManagementDbContext>().PpmTeams.Where(t => t.Id == teamId).ExecuteDeleteAsync(ct);
            await sp.GetRequiredService<IProductManagementDbContext>().ProductTeams.Where(t => t.Id == teamId).ExecuteDeleteAsync(ct);
        }

        var poisonedEvent = new TeamDetailsUpdatedEvent(
            id: teamId,
            key: teamKey,
            code: new TeamCode(code),
            name: new string('x', 200),
            description: null,
            previous: new TeamDetails(new TeamCode(code), sourceName, null),
            EventActor.System,
            // Later than the Planning copy's watermark, which the real clock set when the copy was made; an
            // older change would be skipped rather than fail.
            timestamp: Instant.FromUtc(2099, 1, 1, 0, 0));

        // Act
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(poisonedEvent);
        }

        // Assert — the other modules' copies are rebuilt while Planning's handler is still retrying: each handler
        // is its own chain, so Planning's failure neither runs before them nor retries them.
        Assert.True(await WaitFor(
            async sp => await sp.GetRequiredService<IWorkDbContext>().WorkTeams.AnyAsync(t => t.Id == teamId, ct)
                && await sp.GetRequiredService<IProjectPortfolioManagementDbContext>().PpmTeams.AnyAsync(t => t.Id == teamId, ct)
                && await sp.GetRequiredService<IProductManagementDbContext>().ProductTeams.AnyAsync(t => t.Id == teamId, ct),
            TimeSpan.FromSeconds(15), ct), "the Work, PPM and Product copies should be rebuilt despite Planning's handler failing");

        // Assert — Planning's handler dead-letters from its own queue after its own retries; the copies rebuilt
        // above show the other handlers did not fail.
        var store = _factory.Services.GetRequiredService<IMessageStore>();
        List<DeadLetterEnvelope> deadLetters = [];
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(90);
        while (DateTime.UtcNow < deadline && deadLetters.Count == 0)
        {
            await Task.Delay(1000, ct);
            var results = await store.DeadLetters.QueryAsync(
                new DeadLetterEnvelopeQuery { MessageType = typeof(TeamDetailsUpdatedEvent).FullName }, ct);
            deadLetters = results.Envelopes
                .Where(e => e.Envelope.Data is not null
                    && System.Text.Encoding.UTF8.GetString(e.Envelope.Data).Contains(teamId.ToString(), StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var runtime = (WolverineRuntime)_factory.Services.GetRequiredService<IWolverineRuntime>();
        var planningChain = Assert.Single(
            runtime.Handlers.ChainFor(typeof(TeamDetailsUpdatedEvent))!.ByEndpoint,
            c => c.Handlers.Any(h => h.HandlerType == typeof(PlanningTeamChangeEventHandler)));
        var deadLetter = Assert.Single(deadLetters);
        Assert.Equal(Assert.Single(planningChain.Endpoints).Uri, deadLetter.Envelope.Destination);

        await store.DeadLetters.DiscardAsync(new DeadLetterEnvelopeQuery([deadLetter.Id]), ct);
    }

    [Fact]
    public async Task DurableEvent_OnTheQueueNamedForItsType_ReachesEveryHandler()
    {
        // Arrange — a team with all four copies, then the copies removed. An event with several handlers once had
        // one queue named after its type; an envelope stored for that queue before each handler had its own must
        // still reach them all, here by rebuilding every copy from the source team.
        var ct = TestContext.Current.CancellationToken;
        var code = $"L{Guid.NewGuid():N}"[..8].ToUpperInvariant();
        var name = $"Legacy Queue Team {code}";

        Guid teamId;
        int teamKey;
        using (var scope = _factory.Services.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IDispatcher>().Send(
                new CreateTeamCommand(name, new TeamCode(code), null, new LocalDate(2026, 1, 15)), ct);
            Assert.True(result.IsSuccess, result.IsFailure ? result.Error : null);
            (teamId, teamKey) = (result.Value.Id, result.Value.Key);
        }

        Assert.True(await WaitFor(sp => AllTeamCopiesExist(sp, teamId, ct), TimeSpan.FromSeconds(30), ct),
            "every copy should exist before the change under test is made");

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            await sp.GetRequiredService<IWorkDbContext>().WorkTeams.Where(t => t.Id == teamId).ExecuteDeleteAsync(ct);
            await sp.GetRequiredService<IPlanningDbContext>().PlanningTeams.Where(t => t.Id == teamId).ExecuteDeleteAsync(ct);
            await sp.GetRequiredService<IProjectPortfolioManagementDbContext>().PpmTeams.Where(t => t.Id == teamId).ExecuteDeleteAsync(ct);
            await sp.GetRequiredService<IProductManagementDbContext>().ProductTeams.Where(t => t.Id == teamId).ExecuteDeleteAsync(ct);
        }

        var created = new TeamCreatedEvent(teamId, teamKey, new TeamCode(code), name, null, TeamType.Team,
            new LocalDate(2026, 1, 15), null, true, EventActor.System, Now);
        var typeNamedQueue = new Uri($"local://{TypeNamedQueueForwarding.QueueNameFor(typeof(TeamCreatedEvent))}/");

        // Act
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMessageBus>().EndpointFor(typeNamedQueue).SendAsync(created);
        }

        // Assert
        Assert.True(await WaitFor(sp => AllTeamCopiesExist(sp, teamId, ct), TimeSpan.FromSeconds(30), ct),
            "every module's handler should receive an event sent to the queue named for its type");

        var deadLetters = await _factory.Services.GetRequiredService<IMessageStore>().DeadLetters.QueryAsync(
            new DeadLetterEnvelopeQuery { MessageType = typeof(TeamCreatedEvent).FullName }, ct);
        Assert.DoesNotContain(deadLetters.Envelopes, e => e.Envelope.Data is not null
            && System.Text.Encoding.UTF8.GetString(e.Envelope.Data).Contains(teamId.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<bool> AllTeamCopiesExist(IServiceProvider sp, Guid teamId, CancellationToken ct) =>
        await sp.GetRequiredService<IWorkDbContext>().WorkTeams.AnyAsync(t => t.Id == teamId, ct)
            && await sp.GetRequiredService<IPlanningDbContext>().PlanningTeams.AnyAsync(t => t.Id == teamId, ct)
            && await sp.GetRequiredService<IProjectPortfolioManagementDbContext>().PpmTeams.AnyAsync(t => t.Id == teamId, ct)
            && await sp.GetRequiredService<IProductManagementDbContext>().ProductTeams.AnyAsync(t => t.Id == teamId, ct);

    private async Task<bool> WaitFor(Func<IServiceProvider, Task<bool>> condition, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            using var scope = _factory.Services.CreateScope();
            if (await condition(scope.ServiceProvider))
            {
                return true;
            }

            await Task.Delay(250, ct);
        }

        return false;
    }

    private async Task<(int ExpenditureCategoryId, Guid PortfolioId)> SeedProjectPrerequisites(CancellationToken ct)
    {
        using var scope = _factory.Services.CreateScope();
        var ppm = scope.ServiceProvider.GetRequiredService<IProjectPortfolioManagementDbContext>();

        var expenditureCategory = ExpenditureCategory.Create(
            name: $"Cat {Guid.NewGuid():N}"[..12],
            description: "Durable routing test category",
            isCapitalizable: false,
            requiresDepreciation: false);
        var activate = expenditureCategory.Activate();
        Assert.True(activate.IsSuccess, activate.IsFailure ? activate.Error : null);

        var portfolio = ProjectPortfolio.Create(
            name: $"Portfolio {Guid.NewGuid():N}"[..16],
            description: "Durable routing test portfolio",
            roles: null,
            actor: EventActor.System,
            timestamp: Instant.FromUtc(2026, 1, 1, 0, 0));
        // A project can only be created in an active (or on-hold) portfolio.
        var activatePortfolio = portfolio.Activate(PpmActor.System, new LocalDate(2026, 1, 1), Instant.FromUtc(2026, 1, 1, 0, 0));
        Assert.True(activatePortfolio.IsSuccess, activatePortfolio.IsFailure ? activatePortfolio.Error : null);

        ppm.ExpenditureCategories.Add(expenditureCategory);
        ppm.Portfolios.Add(portfolio);
        await ppm.SaveChangesAsync(ct);

        return (expenditureCategory.Id, portfolio.Id);
    }

    private async Task<bool> WaitForWorkProject(Guid projectId, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            using var scope = _factory.Services.CreateScope();
            var work = scope.ServiceProvider.GetRequiredService<IWorkDbContext>();
            if (await work.WorkProjects.AsNoTracking().AnyAsync(p => p.Id == projectId, ct))
            {
                return true;
            }

            await Task.Delay(250, ct);
        }

        return false;
    }
}
