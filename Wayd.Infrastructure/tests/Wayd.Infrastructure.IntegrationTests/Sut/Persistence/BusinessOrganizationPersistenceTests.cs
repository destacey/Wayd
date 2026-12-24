using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Commands;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.BusinessOrganizations.Queries;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Infrastructure.Persistence.Initialization;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// What only SQL Server shows about business organizations: the seeded root and its activity entry, the indexes that
/// keep one root and one use of a code, dated periods surviving a save, and tree changes taking turns.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class BusinessOrganizationPersistenceTests(SqlServerDbContextFixture fixture) : IAsyncLifetime
{
    private static readonly Instant _now = Instant.FromUtc(2026, 5, 1, 8, 0);
    private static readonly LocalDate _january = new(2026, 1, 1);
    private static readonly LocalDate _july = new(2026, 7, 1);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    public async ValueTask InitializeAsync()
    {
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            "DELETE FROM [BusinessOrganizations].[RecordOwnerships]; DELETE FROM [BusinessOrganizations].[ParentPeriods]; DELETE FROM [BusinessOrganizations].[Organizations];",
            TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static async Task Seed(WaydDbContext context)
    {
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(d => d.Now).Returns(_now);
        await new BusinessOrganizationRootSeeder().Initialize(context, dateTimeProvider.Object, TestContext.Current.CancellationToken);
    }

    private static async Task<BusinessOrganizationTree> ReadTree(WaydDbContext context) =>
        new(await context.BusinessOrganizations.Include(o => o.ParentPeriods).ToListAsync(TestContext.Current.CancellationToken),
            await context.RecordOwnerships.Include(o => o.Periods).ToListAsync(TestContext.Current.CancellationToken));

    private static BusinessOrganization Add(WaydDbContext context, BusinessOrganizationTree tree, string code)
    {
        var root = tree.Organizations.Single(o => o.IsRoot);
        var organization = BusinessOrganization.Create(tree, code, new BusinessOrganizationCode(code), null, null, root.Id, _january, null, EventActor.System, _now).Value;
        context.BusinessOrganizations.Add(organization);
        return organization;
    }

    [Fact]
    public async Task Seeder_CreatesOneRootWithItsActivityEntry_HoweverOftenItRuns()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        await using (var context = _fixture.CreateContext())
            await Seed(context);
        await using (var context = _fixture.CreateContext())
            await Seed(context);

        // Assert
        await using var verify = _fixture.CreateContext();
        var root = await verify.BusinessOrganizations.AsNoTracking().SingleAsync(ct);
        root.IsRoot.Should().BeTrue();
        root.Code.Value.Should().Be(BusinessOrganizationRootSeeder.Code);
        var entry = await verify.ActivityLogs.AsNoTracking().SingleAsync(a => a.AggregateId == root.Id, ct);
        entry.EventType.Should().Be(nameof(BusinessOrganizationCreatedEvent));
        entry.Payload.Should().Contain($"\"key\":{root.Key}");
    }

    [Fact]
    public async Task Seeder_LeavesOneRootAndAUsableContext_WhenInstancesStartTogether()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var first = _fixture.CreateContext();
        await using var second = _fixture.CreateContext();

        // Act
        await Task.WhenAll(Seed(first), Seed(second));
        await first.SaveChangesAsync(ct);
        await second.SaveChangesAsync(ct);

        // Assert
        await using var verify = _fixture.CreateContext();
        (await verify.BusinessOrganizations.CountAsync(ct)).Should().Be(1);
    }

    [Fact]
    public async Task Database_RefusesASecondRoot()
    {
        // Arrange
        await using var context = _fixture.CreateContext();
        await Seed(context);
        context.BusinessOrganizations.Add(BusinessOrganization.CreateRoot("Another", new BusinessOrganizationCode("OTHER"), null, EventActor.System, _now).Value);

        // Act
        var act = () => context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<DbUpdateException>()).Which.InnerException!.Message.Should().Contain("IX_Organizations_IsRoot");
    }

    [Fact]
    public async Task Periods_SurviveAMove_ACorrection_ACancelAndADelete()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        Guid emeaId, salesId;
        await using (var context = _fixture.CreateContext())
        {
            await Seed(context);
            var tree = await ReadTree(context);
            emeaId = Add(context, tree, "EMEA").Id;
            salesId = Add(context, tree, "SALES").Id;
            await context.SaveChangesAsync(ct);
        }

        async Task<List<(Guid ParentId, LocalDate Start, LocalDate? End)>> Change(Action<BusinessOrganization, BusinessOrganizationTree> change)
        {
            await using (var context = _fixture.CreateContext())
            {
                var tree = await ReadTree(context);
                change(tree.Find(salesId)!, tree);
                await context.SaveChangesAsync(ct);
            }

            await using var verify = _fixture.CreateContext();
            return [.. (await ReadTree(verify)).Find(salesId)!.ParentPeriods.Select(p => (p.ParentId, p.DateRange.Start, p.DateRange.End))];
        }

        Guid rootId;
        await using (var context = _fixture.CreateContext())
            rootId = await context.BusinessOrganizations.Where(o => o.IsRoot).Select(o => o.Id).SingleAsync(ct);

        // Act
        var moved = await Change((sales, tree) => sales.Move(tree, emeaId, _july, EventActor.System, _now).IsSuccess.Should().BeTrue());
        var corrected = await Change((sales, tree) => sales.CorrectParentPeriod(tree, sales.ParentPeriods[1].Id, emeaId, _july.PlusMonths(1), EventActor.System, _now).IsSuccess.Should().BeTrue());
        var canceled = await Change((sales, tree) => sales.CancelMove(tree, sales.ParentPeriods[1].Id, EventActor.System, _now).IsSuccess.Should().BeTrue());
        await using (var context = _fixture.CreateContext())
        {
            var tree = await ReadTree(context);
            var sales = tree.Find(salesId)!;
            sales.Delete(tree, EventActor.System, _now).IsSuccess.Should().BeTrue();
            context.BusinessOrganizations.Remove(sales);
            await context.SaveChangesAsync(ct);
        }

        // Assert
        moved.Should().Equal((rootId, _january, _july.PlusDays(-1)), (emeaId, _july, null));
        corrected.Should().Equal((rootId, _january, new LocalDate(2026, 7, 31)), (emeaId, new LocalDate(2026, 8, 1), null));
        canceled.Should().Equal((rootId, _january, null));
        await using var after = _fixture.CreateContext();
        (await ReadTree(after)).Organizations.Should().HaveCount(2);
        (await after.ActivityLogs.AnyAsync(a => a.AggregateId == salesId && a.EventType == nameof(BusinessOrganizationDeletedEvent), ct)).Should().BeTrue();
    }

    [Fact]
    public async Task OwnerPeriods_SurviveAChange_AHandover_AndACorrectionThatJoinsThem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var crew = new OwnershipSubjectTypeDescriptor("test.persistence.crew", "Crew", "Crew");
        var crewId = Guid.CreateVersion7();
        Guid emeaId, apacId;
        await using (var context = _fixture.CreateContext())
        {
            await Seed(context);
            var tree = await ReadTree(context);
            emeaId = Add(context, tree, "EMEA").Id;
            apacId = Add(context, tree, "APAC").Id;
            context.RecordOwnerships.Add(RecordOwnership.Create(tree, crew, crewId, emeaId, _january, lastDay: null, EventActor.System, _now).Value);
            await context.SaveChangesAsync(ct);
        }

        async Task<List<(Guid OrganizationId, LocalDate Start, LocalDate? End)>> Change(Func<BusinessOrganizationTree, RecordOwnership, Result> change)
        {
            await using (var context = _fixture.CreateContext())
            {
                var tree = await ReadTree(context);
                change(tree, tree.FindOwnership(crew, crewId)!).IsSuccess.Should().BeTrue();
                await context.SaveChangesAsync(ct);
            }

            await using var verify = _fixture.CreateContext();
            return [.. (await ReadTree(verify)).FindOwnership(crew, crewId)!.Periods.Select(p => (p.OrganizationId, p.DateRange.Start, p.DateRange.End))];
        }

        // Act
        var changed = await Change((tree, ownership) => ownership.ChangeOwner(tree, apacId, _july, lastDay: null, EventActor.System, _now));
        var handedOver = await Change((tree, _) => tree.Find(apacId)!.End(tree, _july.PlusDays(30), emeaId, EventActor.System, _now));
        var corrected = await Change((tree, ownership) => ownership.CorrectPeriod(tree, ownership.Periods[1].Id, emeaId, _july, EventActor.System, _now));

        // Assert
        changed.Should().Equal((emeaId, _january, _july.PlusDays(-1)), (apacId, _july, null));
        handedOver.Should().Equal((emeaId, _january, _july.PlusDays(-1)), (apacId, _july, _july.PlusDays(30)), (emeaId, _july.PlusDays(31), null));
        corrected.Should().Equal((emeaId, _january, null));
        await using var after = _fixture.CreateContext();
        var entries = await after.ActivityLogs.AsNoTracking()
            .Where(a => a.AggregateId == RecordOwnership.IdFor(crew, crewId))
            .Select(a => new { a.EventType, a.DomainArea, OnRecord = a.RelatedAggregates.Any(r => r.AggregateId == crewId) })
            .ToListAsync(ct);
        entries.Select(e => e.EventType).Should().BeEquivalentTo(
            nameof(RecordOwnerChangedEvent), nameof(RecordOwnerChangedEvent), nameof(RecordOwnerChangedEvent), nameof(RecordOwnerPeriodCorrectedEvent));
        entries.Should().OnlyContain(e => e.OnRecord && e.DomainArea == "BusinessOrganizations");
    }

    private static BusinessOrganizationCommandScope TreeScope(WaydDbContext context)
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(Guid.CreateVersion7().ToString());
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(d => d.Now).Returns(_now);
        return new BusinessOrganizationCommandScope(context, currentUser.Object, dateTimeProvider.Object);
    }

    private static RecordOwnershipWriter Writer(WaydDbContext context)
    {
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(d => d.Now).Returns(_now);
        return new RecordOwnershipWriter(context, dateTimeProvider.Object, Mock.Of<IFeatureFlags>(), Mock.Of<ICurrentPrincipal>());
    }

    /// <param name="exists">Whether the record exists, asked each time the handler looks for it. Null when it always does.</param>
    private static ChangeRecordOwnerCommandHandler ChangeOwnerHandler(
        WaydDbContext context, OwnershipSubjectTypeDescriptor crew, Func<Guid, Task<bool>>? exists = null)
    {
        var subjectType = new Mock<IOwnershipSubjectType>();
        subjectType.SetupGet(t => t.Descriptor).Returns(crew);
        subjectType.Setup(t => t.Resolve(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid id, CancellationToken _) => exists is null || await exists(id) ? new OwnershipSubjectAccess("Crew One", CanAssign: true) : null);
        subjectType.Setup(t => t.GetParentPeriods(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var principal = Mock.Of<ICurrentPrincipal>(p =>
            p.HasPermission(OwnershipSubjectResolver.ViewPermission, It.IsAny<CancellationToken>()) == Task.FromResult(true));
        return new ChangeRecordOwnerCommandHandler(
            new RecordOwnershipCommandScope(TreeScope(context), new OwnershipSubjectResolver([subjectType.Object], principal)));
    }

    /// <summary>A registered kind of record, and two organizations beneath the root.</summary>
    private async Task<(OwnershipSubjectTypeDescriptor Crew, Guid EmeaId, Guid ApacId)> SeedOwners()
    {
        var crew = new OwnershipSubjectTypeDescriptor($"test.commands.{Guid.NewGuid():N}", "Crew", "Crew");
        OwnershipSubjectTypes.Register(crew);
        await using var context = _fixture.CreateContext();
        await Seed(context);
        var tree = await ReadTree(context);
        var (emea, apac) = (Add(context, tree, "EMEA"), Add(context, tree, "APAC"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (crew, emea.Id, apac.Id);
    }

    [Fact]
    public async Task OwnershipCommands_LoadWhatTheyCheck_FromSettingAnOwnerToDeletingTheRecord()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (crew, emeaId, apacId) = await SeedOwners();
        var crewId = Guid.CreateVersion7();

        async Task<T> Run<T>(Func<WaydDbContext, Task<T>> run)
        {
            await using var context = _fixture.CreateContext();
            return await run(context);
        }

        // Act
        var set = await Run(c => ChangeOwnerHandler(c, crew).Handle(new ChangeRecordOwnerCommand(crew.Key, crewId, emeaId, _january), ct));
        var changed = await Run(c => ChangeOwnerHandler(c, crew).Handle(new ChangeRecordOwnerCommand(crew.Key, crewId, apacId, _july, _july.PlusDays(9)), ct));
        var refused = await Run(c => new EndBusinessOrganizationCommandHandler(TreeScope(c)).Handle(new EndBusinessOrganizationCommand(emeaId, _july), ct));
        var ended = await Run(c => new EndBusinessOrganizationCommandHandler(TreeScope(c)).Handle(new EndBusinessOrganizationCommand(emeaId, _july, apacId), ct));
        var owners = await Run(async c => (await ReadTree(c)).FindOwnership(crew, crewId)!.Periods.Select(p => (p.OrganizationId, p.DateRange.Start, p.DateRange.End)).ToList());
        var deletedWhileOwner = await Run(c => new DeleteBusinessOrganizationCommandHandler(TreeScope(c)).Handle(new DeleteBusinessOrganizationCommand(apacId), ct));
        await Run(async c =>
        {
            await using var removal = await Writer(c).BeginRemoval(crew.Key, [crewId], EventActor.System, ct);
            await c.SaveChangesAsync(ct);
            await removal.CommitAsync(ct);
            return true;
        });
        var deletedAfter = await Run(c => new DeleteBusinessOrganizationCommandHandler(TreeScope(c)).Handle(new DeleteBusinessOrganizationCommand(apacId), ct));

        // Assert
        (set.IsSuccess, changed.IsSuccess).Should().Be((true, true));
        refused.Error.Should().Contain("still owns 1 record");
        ended.IsSuccess.Should().BeTrue();
        owners.Should().Equal((emeaId, _january, _july.PlusDays(-1)), (apacId, _july, null));
        deletedWhileOwner.Error.Should().Contain("own records");
        deletedAfter.IsSuccess.Should().BeTrue("nothing names it once the record is gone");
        await using var verify = _fixture.CreateContext();
        (await verify.RecordOwnerships.AnyAsync(ct)).Should().BeFalse();
        (await verify.Set<RecordOwnerPeriod>().AnyAsync(ct)).Should().BeFalse();
        (await verify.ActivityLogs.AnyAsync(a => a.EventType == nameof(RecordOwnershipRemovedEvent) && a.RelatedAggregates.Any(r => r.AggregateId == crewId), ct)).Should().BeTrue();
    }

    [Fact]
    public async Task ChangingAnOwner_WaitsForAnOrganizationThatIsEnding_AndIsThenRefused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (crew, emeaId, _) = await SeedOwners();
        await using var first = _fixture.CreateContext();
        await using var second = _fixture.CreateContext();
        var ending = await ((IBusinessOrganizationsDbContext)first).BeginBusinessOrganizationTreeChange(ct);
        var tree = await ReadTree(first);
        tree.Find(emeaId)!.End(tree, _july, successorId: null, EventActor.System, _now).IsSuccess.Should().BeTrue();
        await first.SaveChangesAsync(ct);

        // Act
        var waiting = ChangeOwnerHandler(second, crew).Handle(new ChangeRecordOwnerCommand(crew.Key, Guid.CreateVersion7(), emeaId, _january), ct);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        var finishedWhileHeld = waiting.IsCompleted;
        await ending.CommitAsync(ct);
        await ending.DisposeAsync();
        var result = await waiting;

        // Assert
        finishedWhileHeld.Should().BeFalse("the owner must be checked against the tree the end leaves");
        result.Error.Should().Contain("EMEA is not in the tree");
    }

    [Fact]
    public async Task ChangingAnOwner_WaitsForTheRecordBeingDeleted_AndThenDoesNotFindIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (crew, emeaId, _) = await SeedOwners();

        // A level label stands in for the module's record, so whether it exists is read from the database.
        var record = BusinessOrganizationLevelLabel.Create($"Record {Guid.NewGuid():N}", null, 1, EventActor.System, _now).Value;
        await using (var setup = _fixture.CreateContext())
        {
            setup.BusinessOrganizationLevelLabels.Add(record);
            await setup.SaveChangesAsync(ct);
        }

        await using var deleting = _fixture.CreateContext();
        await using var assigning = _fixture.CreateContext();
        var removal = await Writer(deleting).BeginRemoval(crew.Key, [record.Id], EventActor.System, ct);
        await deleting.BusinessOrganizationLevelLabels.Where(l => l.Id == record.Id).ExecuteDeleteAsync(ct);

        // Act
        var waiting = ChangeOwnerHandler(assigning, crew, id => assigning.BusinessOrganizationLevelLabels.AnyAsync(l => l.Id == id, ct))
            .Handle(new ChangeRecordOwnerCommand(crew.Key, record.Id, emeaId, _january), ct);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        var finishedWhileHeld = waiting.IsCompleted;
        await removal.CommitAsync(ct);
        await removal.DisposeAsync();
        var result = await waiting;

        // Assert
        finishedWhileHeld.Should().BeFalse("the record must be looked for after the delete has committed");
        result.Error.Should().Be(RecordOwnershipErrors.SubjectNotFound);
        await using var verify = _fixture.CreateContext();
        (await verify.RecordOwnerships.AnyAsync(ct)).Should().BeFalse("the ownership would outlive its record");
    }

    [Fact]
    public async Task DeletingARecord_WaitsForItsOwnerBeingSet_AndThenRemovesIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (crew, emeaId, _) = await SeedOwners();
        var crewId = Guid.CreateVersion7();
        await using var assigning = _fixture.CreateContext();
        await using var deleting = _fixture.CreateContext();
        var change = await ((IBusinessOrganizationsDbContext)assigning).BeginBusinessOrganizationTreeChange(ct);
        assigning.RecordOwnerships.Add(
            RecordOwnership.Create(await ReadTree(assigning), crew, crewId, emeaId, _january, lastDay: null, EventActor.System, _now).Value);
        await assigning.SaveChangesAsync(ct);

        // Act
        var waiting = Writer(deleting).BeginRemoval(crew.Key, [crewId], EventActor.System, ct);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        var startedWhileHeld = waiting.IsCompleted;
        await change.CommitAsync(ct);
        await change.DisposeAsync();
        await using (var removal = await waiting)
        {
            await deleting.SaveChangesAsync(ct);
            await removal.CommitAsync(ct);
        }

        // Assert
        startedWhileHeld.Should().BeFalse("the delete must see the owner being set");
        await using var verify = _fixture.CreateContext();
        (await verify.RecordOwnerships.AnyAsync(ct)).Should().BeFalse();
    }

    [Fact]
    public async Task GetRecordOwners_FindsWhatIsSetOnTheRecord_AndTheRootBeforeIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var crew = new OwnershipSubjectTypeDescriptor($"test.owners.{Guid.NewGuid():N}", "Crew", "Crew");
        OwnershipSubjectTypes.Register(crew);
        var crewId = Guid.CreateVersion7();
        Guid emeaId;
        await using (var context = _fixture.CreateContext())
        {
            await Seed(context);
            var tree = await ReadTree(context);
            emeaId = Add(context, tree, "EMEA").Id;
            context.RecordOwnerships.Add(RecordOwnership.Create(tree, crew, crewId, emeaId, _july, lastDay: null, EventActor.System, _now).Value);
            await context.SaveChangesAsync(ct);
        }

        var subjectType = new Mock<IOwnershipSubjectType>();
        subjectType.SetupGet(t => t.Descriptor).Returns(crew);
        subjectType.Setup(t => t.GetParentPeriods(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var read = _fixture.CreateContext();
        var handler = new GetRecordOwnersQueryHandler(read, new OwnershipSubjectResolver([subjectType.Object], Mock.Of<ICurrentPrincipal>()));

        // Act
        var owners = (await handler.Handle(new GetRecordOwnersQuery(crew.Key, [crewId], _july.PlusDays(-1), _july), ct)).Value;

        // Assert
        var rootId = await read.BusinessOrganizations.Where(o => o.IsRoot).Select(o => o.Id).SingleAsync(ct);
        owners.Of(crewId).Select(p => p.OrganizationId).Should().Equal(rootId, emeaId);
        var canBeDeleted = await new GetBusinessOrganizationQueryHandler(read, Mock.Of<ISystemCalendar>())
            .Handle(new GetBusinessOrganizationQuery(new IdOrKey(emeaId.ToString())), ct);
        canBeDeleted!.CanBeDeleted.Should().BeFalse("it owns a record");
    }

    [Fact]
    public async Task BeginTreeChange_WaitsForAnotherChange_AndThenReadsWhatItSaved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using (var setup = _fixture.CreateContext())
            await Seed(setup);

        await using var first = _fixture.CreateContext();
        await using var second = _fixture.CreateContext();
        var firstChange = await ((IBusinessOrganizationsDbContext)first).BeginBusinessOrganizationTreeChange(ct);
        Add(first, await ReadTree(first), "EMEA");
        await first.SaveChangesAsync(ct);

        // Act
        var waiting = ((IBusinessOrganizationsDbContext)second).BeginBusinessOrganizationTreeChange(ct);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        var startedWhileHeld = waiting.IsCompleted;
        await firstChange.CommitAsync(ct);
        await firstChange.DisposeAsync();
        await using var secondChange = await waiting;
        var seen = await ReadTree(second);

        // Assert
        startedWhileHeld.Should().BeFalse("the second change must wait for the first");
        seen.Organizations.Select(o => o.Code.Value).Should().Contain("EMEA");
    }

    [Fact]
    public async Task ReorderingLabels_WaitsForAnotherReorder_AndLeavesTheOrderTheLastOneAskedFor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        BusinessOrganizationLevelLabel[] labels = [.. new[] { "First", "Second", "Third" }.Select((name, order) => BusinessOrganizationLevelLabel.Create(name, null, order, EventActor.System, _now).Value)];
        await using (var setup = _fixture.CreateContext())
        {
            await Seed(setup);
            await setup.BusinessOrganizationLevelLabels.ExecuteDeleteAsync(ct);
            setup.BusinessOrganizationLevelLabels.AddRange(labels);
            await setup.SaveChangesAsync(ct);
        }

        await using var first = _fixture.CreateContext();
        await using var second = _fixture.CreateContext();
        var firstChange = await ((IBusinessOrganizationsDbContext)first).BeginBusinessOrganizationTreeChange(ct);
        BusinessOrganizationLevelLabel.Reorder(
            await first.BusinessOrganizationLevelLabels.ToListAsync(ct), [labels[1].Id, labels[0].Id, labels[2].Id], EventActor.System, _now);
        await first.SaveChangesAsync(ct);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(Guid.CreateVersion7().ToString());
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(d => d.Now).Returns(_now);
        var handler = new ReorderBusinessOrganizationLevelLabelsCommandHandler(
            new BusinessOrganizationCommandScope(second, currentUser.Object, dateTimeProvider.Object));

        // Act
        var waiting = handler.Handle(new ReorderBusinessOrganizationLevelLabelsCommand([labels[0].Id, labels[2].Id, labels[1].Id]), ct);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        var finishedWhileHeld = waiting.IsCompleted;
        await firstChange.CommitAsync(ct);
        await firstChange.DisposeAsync();
        var result = await waiting;

        // Assert
        finishedWhileHeld.Should().BeFalse("the second reorder must wait for the first");
        result.IsSuccess.Should().BeTrue();
        await using var check = _fixture.CreateContext();
        var names = await check.BusinessOrganizationLevelLabels.OrderBy(l => l.Order).Select(l => l.Name).ToListAsync(ct);
        names.Should().Equal("First", "Third", "Second");
    }

    [Fact]
    public async Task BeginTreeChange_LeavesNoTransactionOpen_WhenItStopsWaitingForAnotherChange()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using (var setup = _fixture.CreateContext())
            await Seed(setup);

        await using var first = _fixture.CreateContext();
        await using var second = _fixture.CreateContext();
        await using var firstChange = await ((IBusinessOrganizationsDbContext)first).BeginBusinessOrganizationTreeChange(ct);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);

        // Act
        var waiting = ((IBusinessOrganizationsDbContext)second).BeginBusinessOrganizationTreeChange(stop.Token);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        var startedWhileHeld = waiting.IsCompleted;
        await stop.CancelAsync();
        var act = async () => await waiting;

        // Assert
        startedWhileHeld.Should().BeFalse("the second change must still be waiting when it is stopped");
        await act.Should().ThrowAsync<Exception>();
        second.Database.CurrentTransaction.Should().BeNull("a later save on this context would join it and be rolled back");
    }
}
