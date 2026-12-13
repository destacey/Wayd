using System.Data.Common;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Wayd.Common.Domain.Activities;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ModuleManagement;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Application.Identity;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Migrators.MSSQL.Migrations;
using Wayd.Infrastructure.Persistence.Activities;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves the T-SQL a module's migration runs to seed an existing instance: a former flag decides, then the module's
/// data, a module seeded on turns on what it requires, and a stored switch is left alone.
/// </summary>
/// <remarks>
/// Every case runs on an instance with users, which is what an existing instance is; the fixture's database is shared,
/// so the modules here have names no declared module has, and their data is a feature flag row each test controls.
/// </remarks>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ModuleSwitchSeedTests(SqlServerDbContextFixture fixture)
{
    private const string Module = "seed-test-module";
    private const string Required = "seed-test-required";
    private const string Flag = "seed-test-former-flag";
    private const string Marker = "seed-test-data";

    private static readonly string DataThatCounts =
        $"SELECT 1 FROM [FeatureManagement].[FeatureFlags] WHERE [Name] = N'{Marker}'";

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    public async Task Sql_GivesTheModuleItsFormerFlagsState_WhateverItsData(bool flagEnabled, bool hasData, bool expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        await AddFlag(Flag, flagEnabled, ct);
        if (hasData)
            await AddFlag(Marker, false, ct);

        // Act
        await Run(ModuleSwitchSeed.Sql(new ModuleSwitchSeed(Module, FormerFlag: Flag, DataThatCounts: [DataThatCounts])), ct);

        // Assert
        (await States(ct))[Module].Should().Be(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sql_WithNoFormerFlag_TurnsTheModuleOnOnlyWhenItsDataExists(bool hasData)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        if (hasData)
            await AddFlag(Marker, false, ct);

        // Act
        await Run(ModuleSwitchSeed.Sql(new ModuleSwitchSeed(Module, DataThatCounts: [DataThatCounts])), ct);

        // Assert
        (await States(ct))[Module].Should().Be(hasData);
    }

    [Fact]
    public async Task Sql_TurnsOnWhatAModuleSeededOnRequires()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        await AddFlag(Marker, false, ct);

        // Act
        await Run(ModuleSwitchSeed.Sql(
            new ModuleSwitchSeed(Module, DataThatCounts: [DataThatCounts], RequiredModules: [Required]),
            new ModuleSwitchSeed(Required)), ct);

        // Assert
        var states = await States(ct);
        states[Module].Should().BeTrue();
        states[Required].Should().BeTrue("a module seeded on turns on what it requires");
    }

    [Fact]
    public async Task Sql_LeavesAStoredSwitchAlone()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        await AddFlag(Marker, false, ct);
        await using (var setup = _fixture.CreateContext())
        {
            setup.ModuleSwitches.Add(ModuleSwitch.Seed(
                new ModuleDefinition(Module, "Seed Test", "A module for this test.", "Wayd.SeedTest", FeatureFlagModule.Platform, [], []),
                false, EventActor.System, Instant.FromUtc(2026, 1, 1, 0, 0)));
            await setup.SaveChangesAsync(ct);
        }

        // Act
        await Run(ModuleSwitchSeed.Sql(new ModuleSwitchSeed(Module, DataThatCounts: [DataThatCounts])), ct);

        // Assert
        (await States(ct))[Module].Should().BeFalse();
    }

    [Fact]
    public async Task Sql_RecordsEachSeededSwitch_AsTheEntryALiveSeedWould()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        await AddFlag(Marker, false, ct);

        // Act
        await Run(ModuleSwitchSeed.Sql(new ModuleSwitchSeed(Module, DataThatCounts: [DataThatCounts])), ct);

        // Assert
        await using var context = _fixture.CreateContext();
        var id = ModuleSwitch.IdFor(Module);
        var entry = await context.ActivityLogs.AsNoTracking().SingleAsync(a => a.AggregateId == id, ct);
        var liveEvent = new ModuleSwitchSeededEvent(id, Module, true, EventActor.System, entry.Timestamp) { EventId = entry.EventId };
        AssertMatches(entry, ActivityLogEntryFactory.CreateActivityLogEntry(liveEvent, liveEvent, 0, null));
    }

    [Fact]
    public async Task Sql_TurnsOnAStoredSwitchASeededModuleRequires_AndRecordsIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        await AddFlag(Marker, false, ct);
        await Run(ModuleSwitchSeed.Sql(new ModuleSwitchSeed(Required)), ct);

        // Act
        await Run(ModuleSwitchSeed.Sql(new ModuleSwitchSeed(Module, DataThatCounts: [DataThatCounts], RequiredModules: [Required])), ct);

        // Assert
        (await States(ct))[Required].Should().BeTrue();

        await using var context = _fixture.CreateContext();
        var id = ModuleSwitch.IdFor(Required);
        var entry = await context.ActivityLogs.AsNoTracking()
            .SingleAsync(a => a.AggregateId == id && a.EventType == nameof(ModuleTurnedOnEvent), ct);
        var liveEvent = new ModuleTurnedOnEvent(id, Required, EventActor.System, entry.Timestamp) { EventId = entry.EventId };
        AssertMatches(entry, ActivityLogEntryFactory.CreateActivityLogEntry(liveEvent, liveEvent, 0, null));
    }

    [Fact]
    public void SeedExistingInstancesSql_SeedsProductAndDemandManagementFromTheirFormerFlags()
    {
        // Act
        var sql = AddModuleSwitches.SeedExistingInstancesSql;

        // Assert
        sql.Should().Contain($"[Name] = N'{Modules.Names.ProductManagement}'")
            .And.Contain($"[Name] = N'{Modules.Names.DemandManagement}'")
            .And.Contain($"'{ModuleSwitch.IdFor(Modules.Names.ProductManagement)}'")
            .And.Contain($"'{ModuleSwitch.IdFor(Modules.Names.DemandManagement)}'");
    }

    private async Task Reset(CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var ids = new[] { ModuleSwitch.IdFor(Module), ModuleSwitch.IdFor(Required) };
        await context.ActivityLogs.Where(a => ids.Contains(a.AggregateId)).ExecuteDeleteAsync(ct);
        await context.ModuleSwitches.Where(m => m.Name == Module || m.Name == Required).ExecuteDeleteAsync(ct);
        await context.FeatureFlags.Where(f => f.Name == Flag || f.Name == Marker).ExecuteDeleteAsync(ct);

        if (!await context.Set<ApplicationUser>().AnyAsync(ct))
        {
            context.Set<ApplicationUser>().Add(new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = "seed@acme.example",
                NormalizedUserName = "SEED@ACME.EXAMPLE",
                Email = "seed@acme.example",
                NormalizedEmail = "SEED@ACME.EXAMPLE",
                SecurityStamp = Guid.NewGuid().ToString(),
                IsActive = true,
                LoginProvider = LoginProviders.Wayd,
            });
            await context.SaveChangesAsync(ct);
        }
    }

    private static void AssertMatches(ActivityLogEntry entry, ActivityLogEntry expected)
    {
        entry.Should().BeEquivalentTo(expected, options => options
            .Including(e => e.EventType)
            .Including(e => e.Category)
            .Including(e => e.EventVersion)
            .Including(e => e.DomainArea)
            .Including(e => e.AggregateType)
            .Including(e => e.AggregateId)
            .Including(e => e.ActorKind)
            .Including(e => e.UserId)
            .Including(e => e.EmployeeId)
            .Including(e => e.Ordinal)
            .Including(e => e.CorrelationId)
            .Including(e => e.Summary));
        JsonNode.DeepEquals(JsonNode.Parse(entry.Payload), JsonNode.Parse(expected.Payload))
            .Should().BeTrue($"the seeded payload {entry.Payload} should match the serialized event {expected.Payload}");
    }

    private async Task AddFlag(string name, bool isEnabled, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        context.FeatureFlags.Add(FeatureFlag.Create(new FeatureFlagDefinition(
            name, name, "A flag for this test.", FeatureFlagModule.Platform, DefaultEnabled: isEnabled)).Value);
        await context.SaveChangesAsync(ct);
    }

    private async Task<Dictionary<string, bool>> States(CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        return await context.ModuleSwitches.AsNoTracking()
            .Where(m => m.Name == Module || m.Name == Required)
            .ToDictionaryAsync(m => m.Name, m => m.IsEnabled, ct);
    }

    private async Task Run(string sql, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        DbConnection connection = context.Database.GetDbConnection();
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(ct);
    }
}
