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
/// A case runs on an instance with users, which is what an existing instance is, unless it says otherwise. The rules
/// are tried on modules with names no declared module has, whose data is a feature flag row each test controls.
/// </remarks>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ModuleSwitchSeedTests(SqlServerDbContextFixture fixture)
{
    private const string Module = "seed-test-module";
    private const string Required = "seed-test-required";
    private const string Flag = "seed-test-former-flag";
    private const string Marker = "seed-test-data";

    /// <summary>Every module and flag these tests store, cleared before each.</summary>
    private static readonly string[] Names =
        [Module, Required, Flag, Marker, Modules.Names.ProductManagement, Modules.Names.DemandManagement];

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
    public async Task Sql_StoresNothing_OnAnInstanceWithNoUsers()
    {
        // Arrange — a new instance, whose modules the startup seeder stores off
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        await _fixture.ResetIdentityData(ct);
        await AddFlag(Flag, true, ct);

        // Act
        await Run(ModuleSwitchSeed.Sql(new ModuleSwitchSeed(Module, FormerFlag: Flag)), ct);

        // Assert
        (await States(ct)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task SeedExistingInstancesSql_GivesEachModuleItsFormerFlagsState(bool productManagement, bool demandManagement)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        await AddFlag(Modules.Names.ProductManagement, productManagement, ct);
        await AddFlag(Modules.Names.DemandManagement, demandManagement, ct);

        // Act
        await Run(AddModuleSwitches.SeedExistingInstancesSql, ct);

        // Assert
        var states = await States(ct);
        states[Modules.Names.ProductManagement].Should().Be(productManagement);
        states[Modules.Names.DemandManagement].Should().Be(demandManagement);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RestoreFormerFlagsSql_KeepsEachModulesState_ThroughARollbackAndASecondUpgrade(bool flagsWereStored)
    {
        // Arrange — the current version archived the former flags, or the instance is newer than they are
        var ct = TestContext.Current.CancellationToken;
        await Reset(ct);
        await using (var setup = _fixture.CreateContext())
        {
            setup.ModuleSwitches.Add(ModuleSwitch.Seed(Modules.ProductManagement, true, EventActor.System, Instant.FromUtc(2026, 1, 1, 0, 0)));
            setup.ModuleSwitches.Add(ModuleSwitch.Seed(Modules.DemandManagement, false, EventActor.System, Instant.FromUtc(2026, 1, 1, 0, 0)));
            await setup.SaveChangesAsync(ct);
        }
        if (flagsWereStored)
        {
            await AddFlag(Modules.Names.ProductManagement, false, ct, archived: true);
            await AddFlag(Modules.Names.DemandManagement, false, ct, archived: true);
        }

        // Act
        await Run(AddModuleSwitches.RestoreFormerFlagsSql, ct);

        // Assert
        await using (var context = _fixture.CreateContext())
        {
            var flags = await context.FeatureFlags.AsNoTracking()
                .Where(f => f.Name == Modules.Names.ProductManagement || f.Name == Modules.Names.DemandManagement)
                .ToDictionaryAsync(f => f.Name, ct);
            flags[Modules.Names.ProductManagement].IsEnabled.Should().BeTrue();
            flags[Modules.Names.DemandManagement].IsEnabled.Should().BeFalse();
            flags.Values.Should().OnlyContain(f => !f.IsArchived);
            flags[Modules.Names.ProductManagement].Module.Should().Be(FeatureFlagModule.ProductManagement);
            flags[Modules.Names.DemandManagement].Module.Should().Be(FeatureFlagModule.DemandManagement);

            // The rollback drops the table; upgrading again seeds it from the flags.
            await context.ModuleSwitches.Where(m => Names.Contains(m.Name)).ExecuteDeleteAsync(ct);
        }
        await Run(AddModuleSwitches.SeedExistingInstancesSql, ct);
        var states = await States(ct);
        states[Modules.Names.ProductManagement].Should().BeTrue();
        states[Modules.Names.DemandManagement].Should().BeFalse();
    }

    private async Task Reset(CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var ids = Names.Select(ModuleSwitch.IdFor).ToArray();
        await context.ActivityLogs.Where(a => ids.Contains(a.AggregateId)).ExecuteDeleteAsync(ct);
        await context.ModuleSwitches.Where(m => Names.Contains(m.Name)).ExecuteDeleteAsync(ct);
        await context.FeatureFlags.Where(f => Names.Contains(f.Name)).ExecuteDeleteAsync(ct);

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

    private async Task AddFlag(string name, bool isEnabled, CancellationToken ct, bool archived = false)
    {
        await using var context = _fixture.CreateContext();
        var group = Modules.Find(name)?.FlagGroup ?? FeatureFlagModule.Platform;
        var flag = FeatureFlag.Create(new FeatureFlagDefinition(name, name, "A flag for this test.", group, DefaultEnabled: isEnabled)).Value;
        if (archived)
            flag.Archive();
        context.FeatureFlags.Add(flag);
        await context.SaveChangesAsync(ct);
    }

    private async Task<Dictionary<string, bool>> States(CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        return await context.ModuleSwitches.AsNoTracking()
            .Where(m => Names.Contains(m.Name))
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
