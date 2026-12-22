using Microsoft.EntityFrameworkCore;
using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Activities;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Scoring;
using Wayd.Common.Domain.Scoring;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Infrastructure.Persistence.Initialization;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves a scoring model's history reaches the activity log through a real save: the creation of a family and its
/// version 1 once their keys are assigned, the deletion of both, and the starter model the seeder creates.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ScoringModelActivityTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 5, 1, 8, 0, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task SaveChanges_RecordsTheCreationWithTheAssignedKey_AndTheDeletion()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var context = _fixture.CreateContext();
        var family = ScoringModelFamily.Create($"Atlas model {Guid.NewGuid():N}", "Deleted with its children.", EventActor.System, Now,
            scales: [("Impact", [("High", 8m), ("Low", 1m)])],
            criteria: [("Business Value", "BV", null, null, "Impact")],
            outputs: [("Score", "Score", "BV", true)]);
        var version = family.Versions.Single();
        context.ScoringModelFamilies.Add(family);
        await context.SaveChangesAsync(ct);

        family.Delete(EventActor.System, Now.Plus(Duration.FromHours(1))).IsSuccess.Should().BeTrue();
        context.ScoringModels.Remove(version);
        context.ScoringModelFamilies.Remove(family);

        // Act
        await context.SaveChangesAsync(ct);

        // Assert
        var familyEntries = await Entries(context, family.Id, ct);
        familyEntries.Select(e => e.EventType).Should().Equal(nameof(ScoringModelFamilyCreatedEvent), nameof(ScoringModelFamilyDeletedEvent));
        familyEntries.Should().OnlyContain(e => e.AggregateType == "ScoringModelFamily" && e.DomainArea == "Scoring");
        familyEntries[0].Payload.Should().Contain($"\"key\":{family.Key}", "the creation event was raised once the key was assigned");
        familyEntries[0].Payload.Should().Contain($"\"firstVersionId\":\"{version.Id}\"");

        var versionEntries = await Entries(context, version.Id, ct);
        versionEntries.Select(e => e.EventType).Should().Equal(nameof(ScoringModelCreatedEventV2), nameof(ScoringModelDeletedEventV2));
        versionEntries.Should().OnlyContain(e => e.AggregateType == "ScoringModel" && e.DomainArea == "Scoring");
        versionEntries[0].Payload.Should().Contain($"\"key\":{version.Key}");
        versionEntries[0].Payload.Should().Contain($"\"familyId\":\"{family.Id}\"");

        (await context.ScoringModels.AnyAsync(m => m.Id == version.Id, ct)).Should().BeFalse();
        (await context.ScoringModelFamilies.AnyAsync(f => f.Id == family.Id, ct)).Should().BeFalse();
    }

    private static Task<List<ActivityLogEntry>> Entries(WaydDbContext context, Guid aggregateId, CancellationToken ct) =>
        context.ActivityLogs.AsNoTracking()
            .Where(a => a.AggregateId == aggregateId)
            .OrderBy(a => a.Timestamp).ThenBy(a => a.Ordinal)
            .ToListAsync(ct);

    [Fact]
    public async Task Seeder_RecordsTheCreationOfTheModelItSeeds()
    {
        // Arrange — the seeder only runs against an empty table, so every model is removed, as on a fresh install.
        // Other tests in the collection leave portfolios and intake desks pointing at models, so those go first.
        var ct = TestContext.Current.CancellationToken;
        await using (var setup = _fixture.CreateContext())
        {
            await setup.Portfolios.ExecuteUpdateAsync(p => p.SetProperty(x => x.ScoringModelFamilyId, (Guid?)null), ct);
            await setup.IntakeDesks.ExecuteUpdateAsync(d => d.SetProperty(x => x.ScoringModelFamilyId, (Guid?)null), ct);
            await setup.ScoringModels.ExecuteDeleteAsync(ct);
            await setup.ScoringModelFamilies.ExecuteDeleteAsync(ct);
        }

        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(d => d.Now).Returns(Now);

        // Act
        await using (var context = _fixture.CreateContext())
        {
            await new ScoringModelSeeder().Initialize(context, dateTimeProvider.Object, ct);
        }

        // Assert
        await using var verify = _fixture.CreateContext();
        var family = await verify.ScoringModelFamilies.AsNoTracking().SingleAsync(ct);
        var model = await verify.ScoringModels.AsNoTracking().SingleAsync(ct);
        model.FamilyId.Should().Be(family.Id);

        var familyEntry = (await verify.ActivityLogs.AsNoTracking().Where(a => a.AggregateId == family.Id).ToListAsync(ct))
            .Should().ContainSingle().Subject;
        familyEntry.EventType.Should().Be(nameof(ScoringModelFamilyCreatedEvent));
        familyEntry.ActorKind.Should().Be(EventActorKind.System);
        familyEntry.Payload.Should().Contain($"\"key\":{family.Key}", "the event was raised once the key was assigned");

        var entry = (await verify.ActivityLogs.AsNoTracking().Where(a => a.AggregateId == model.Id).ToListAsync(ct))
            .Should().ContainSingle().Subject;
        entry.EventType.Should().Be(nameof(ScoringModelCreatedEventV2));
        entry.ActorKind.Should().Be(EventActorKind.System);
        entry.Payload.Should().Contain($"\"key\":{model.Key}", "the event was raised once the key was assigned");
    }
}
