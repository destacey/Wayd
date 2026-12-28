using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Domain.Authorization;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Web.Api.IntegrationTests.Infrastructure;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// Reads back, through HTTP and from the real activity log, the admin access that users of each test turned on.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class AccessElevationsEndpointTests(WaydSqlServerApiFactory factory)
{
    private const string Elevation = "/api/user-management/elevation";
    private const string Elevations = "/api/user-management/access-elevations";

    private readonly WaydSqlServerApiFactory _factory = factory;

    [Theory]
    [InlineData("active")]
    [InlineData("history")]
    [InlineData("history/filter-options?field=person")]
    public async Task EveryRead_NeedsItsOwnPermission_NotTheOneToViewUsers(string path)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var colleague = await _factory.CreateAuthenticatedClient("Permissions.Users.View");
        var auditor = await Auditor();

        // Act
        var refused = await colleague.Client.GetAsync($"{Elevations}/{path}", ct);
        var allowed = await auditor.GetAsync($"{Elevations}/{path}", ct);

        // Assert
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        allowed.StatusCode.Should().Be(HttpStatusCode.OK, await allowed.Content.ReadAsStringAsync(ct));
    }

    [Fact]
    public async Task AnElevation_IsOnNow_ThenMovesToTheHistoryOnceEnded()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var auditor = await Auditor();
        var admin = await Administrator();

        // Act
        await Start(admin, "Clean up after a leaver", "Roadmaps");
        await admin.Client.PostAsJsonAsync($"{Elevation}/areas", new { areas = new[] { "DemandManagement" } }, ct);
        var activeWhileOn = await ActiveOf(auditor, admin);
        var historyWhileOn = await HistoryOf(auditor, admin);
        await admin.Client.DeleteAsync(Elevation, ct);
        var activeAfter = await ActiveOf(auditor, admin);
        var historyAfter = await HistoryOf(auditor, admin);

        // Assert
        historyWhileOn.Should().BeEmpty();
        activeAfter.Should().BeEmpty();
        var on = activeWhileOn.Should().ContainSingle().Subject;
        var ended = historyAfter.Should().ContainSingle().Subject;
        on.GetProperty("ending").ValueKind.Should().Be(JsonValueKind.Null);
        ended.GetProperty("ending").GetString().Should().Be("EndedEarly");
        ended.GetProperty("endedBy").GetProperty("id").GetString().Should().Be(admin.UserId);
        ended.GetProperty("endsAt").GetDateTimeOffset().Should().BeBefore(on.GetProperty("endsAt").GetDateTimeOffset());
        foreach (var elevation in new[] { on, ended })
        {
            elevation.GetProperty("person").GetProperty("name").GetString().Should().Be("Integration Test");
            elevation.GetProperty("reason").GetString().Should().Be("Clean up after a leaver");
            var areas = elevation.GetProperty("areas").EnumerateArray().ToList();
            areas.Select(a => a.GetProperty("code").GetString()).Should().Equal("Roadmaps", "DemandManagement");
            areas[0].GetProperty("addedAt").ValueKind.Should().Be(JsonValueKind.Null);
            areas[1].GetProperty("addedAt").GetDateTimeOffset().Should().BeAfter(elevation.GetProperty("startedAt").GetDateTimeOffset());
        }
    }

    [Fact]
    public async Task TheHistory_IsFilteredByArea_WhateverTheReasonSays()
    {
        // Arrange
        var auditor = await Auditor();
        var admin = await Administrator();
        await StartAndEnd(admin, "From the start", "Roadmaps", "DemandManagement");
        await StartAndEnd(admin, "demandManagement", "Roadmaps");
        await StartAndEnd(admin, "[\"demandManagement\",\"demandManagement\"]", "Roadmaps");
        await Start(admin, "Added later", "Roadmaps");
        await admin.Client.PostAsJsonAsync($"{Elevation}/areas", new { areas = new[] { "DemandManagement" } }, TestContext.Current.CancellationToken);
        await admin.Client.DeleteAsync(Elevation, TestContext.Current.CancellationToken);

        // Act
        var demandManagement = await HistoryOf(auditor, admin, "&area=DemandManagement");
        var storyMaps = await HistoryOf(auditor, admin, "&area=StoryMaps");

        // Assert
        Reasons(demandManagement).Should().Equal("Added later", "From the start");
        storyMaps.Should().BeEmpty();
    }

    [Fact]
    public async Task TheHistory_StillFindsPastAccessToTimeAway_WhichCanNoLongerBeTurnedOn()
    {
        // Arrange — an elevation as it was recorded while Time Away was an area
        var ct = TestContext.Current.CancellationToken;
        var auditor = await Auditor();
        var admin = await Administrator();
        await StartAndEnd(admin, "Before", "Roadmaps", "DemandManagement");
        using (var scope = _factory.Services.CreateScope())
        {
            var userId = Guid.Parse(admin.UserId);
            await scope.ServiceProvider.GetRequiredService<WaydDbContext>().ActivityLogs
                .Where(a => a.AggregateId == userId && a.EventType.Contains("Elevation"))
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Payload, a => a.Payload.Replace("demandManagement", "timeAway")), ct);
        }

        // Act
        var found = await HistoryOf(auditor, admin, "&area=TimeAway");

        // Assert
        found.Should().ContainSingle().Which.GetProperty("areas").EnumerateArray()
            .Select(a => a.GetProperty("name").GetString()).Should().Equal("Roadmaps", "Time Away");
    }

    [Fact]
    public async Task TheHistory_IsPaged_Sorted_AndFilteredByWhenItStarted()
    {
        // Arrange
        var auditor = await Auditor();
        var admin = await Administrator();
        await StartAndEnd(admin, "First", "Roadmaps");
        await StartAndEnd(admin, "Second", "Roadmaps");
        await StartAndEnd(admin, "Third", "Roadmaps");
        var all = await HistoryOf(auditor, admin);
        var second = all[1].GetProperty("startedAt").GetString();

        // Act
        var page = await HistoryOf(auditor, admin, "&page=2&pageSize=1");
        var from = await HistoryOf(auditor, admin, filter: $"startedAt>={second}");
        var to = await HistoryOf(auditor, admin, filter: $"startedAt<{second}");
        var oldestFirst = await HistoryOf(auditor, admin, "&sort=startedAt%20asc");

        // Assert
        Reasons(all).Should().Equal("Third", "Second", "First");
        Reasons(page).Should().Equal("Second");
        Reasons(from).Should().Equal("Third", "Second");
        Reasons(to).Should().Equal("First");
        Reasons(oldestFirst).Should().Equal("First", "Second", "Third");
    }

    [Fact]
    public async Task TheHistory_IsSortedByName()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var auditor = await Auditor();
        var people = new[] { await Administrator(), await Administrator(), await Administrator() };
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WaydDbContext>();
            foreach (var (person, name) in people.Zip(["Sorted B", "Sorted C", "Sorted A"]))
                await db.Users.Where(u => u.Id == person.UserId).ExecuteUpdateAsync(s => s.SetProperty(u => u.FirstName, name), ct);
        }
        foreach (var (person, name) in people.Zip(["B", "C", "A"]))
            await StartAndEnd(person, name, "Roadmaps");
        var theirs = string.Join('|', people.Select(p => $"person={p.UserId}"));

        // Act
        var ascending = await History(auditor, "&sort=person%20asc", $"({theirs})");
        var descending = await History(auditor, "&sort=person%20desc", $"({theirs})");

        // Assert
        Reasons(ascending).Should().Equal("A", "B", "C");
        Reasons(descending).Should().Equal("C", "B", "A");
    }

    [Fact]
    public async Task ThoseWithoutAName_AreLabelledAndComeLast_InTheHistoryAndItsFilter()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var auditor = await Auditor();
        var (named, unnamed, deleted) = (await Administrator(), await Administrator(), await Administrator());
        await StartAndEnd(unnamed, "Unnamed", "Roadmaps");
        await StartAndEnd(deleted, "Deleted", "Roadmaps");
        await StartAndEnd(named, "Named", "Roadmaps");
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WaydDbContext>();
            await db.Users.Where(u => u.Id == named.UserId).ExecuteUpdateAsync(s => s.SetProperty(u => u.FirstName, " Zoe"), ct);
            await db.Users.Where(u => u.Id == unnamed.UserId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.FirstName, " ").SetProperty(u => u.LastName, " "), ct);
            await db.Users.Where(u => u.Id == deleted.UserId).ExecuteDeleteAsync(ct);
        }
        AuthenticatedClient[] people = [named, unnamed, deleted];
        var theirs = string.Join('|', people.Select(p => $"person={p.UserId}"));

        // Act
        var history = await History(auditor, "&sort=person%20asc", $"({theirs})");
        var options = new List<JsonElement>();
        foreach (var search in new[] { "zoe", "deleted%20user", "unnamed%20user" })
            options.AddRange(await People(auditor, $"&limit=200&search={search}"));

        // Assert
        Reasons(history).Should().Equal("Named", "Deleted", "Unnamed");
        options.Where(o => people.Any(p => p.UserId == o.GetProperty("value").GetString()))
            .Select(o => (o.GetProperty("value").GetString(), o.GetProperty("label").GetString()))
            .Should().Equal((named.UserId, "Zoe Test"), (deleted.UserId, "Deleted user"), (unnamed.UserId, "Unnamed user"));
    }

    [Fact]
    public async Task TheHistory_RefusesAFieldItCannotFilterBy()
    {
        // Arrange
        var auditor = await Auditor();

        // Act
        var response = await auditor.GetAsync($"{Elevations}/history?filter=reason=*x", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task TheFilterOptions_NameThePeopleInTheHistory()
    {
        // Arrange
        var auditor = await Auditor();
        var admin = await Administrator();
        var neverElevated = await Administrator();
        await StartAndEnd(admin, "Once", "Roadmaps");
        await StartAndEnd(admin, "Twice", "Roadmaps");

        // Act
        var found = await People(auditor, "&limit=200&search=integration%20t");
        var notFound = await People(auditor, "&limit=200&search=nobody%20has%20this%20name");

        // Assert
        found.Should().ContainSingle(p => p.GetProperty("value").GetString() == admin.UserId)
            .Which.GetProperty("label").GetString().Should().Be("Integration Test");
        found.Should().NotContain(p => p.GetProperty("value").GetString() == neverElevated.UserId);
        notFound.Should().BeEmpty();
    }

    private static async Task<List<JsonElement>> People(HttpClient reader, string query)
    {
        var options = await reader.GetFromJsonAsync<JsonElement>(
            $"{Elevations}/history/filter-options?field=person{query}", TestContext.Current.CancellationToken);
        return [.. options.GetProperty("options").EnumerateArray()];
    }

    private async Task<HttpClient> Auditor() =>
        (await _factory.CreateAuthenticatedClient("Permissions.AccessElevations.View")).Client;

    private Task<AuthenticatedClient> Administrator() => _factory.CreateAuthenticatedClient(
        [.. Enum.GetValues<ElevationArea>().Select(ApplicationPermissions.PermissionFor).OfType<string>()]);

    private static async Task Start(AuthenticatedClient admin, string reason, params string[] areas)
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await admin.Client.PostAsJsonAsync(Elevation, new { areas, reason, duration = "OneHour" }, ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(ct));
    }

    private static async Task StartAndEnd(AuthenticatedClient admin, string reason, params string[] areas)
    {
        await Start(admin, reason, areas);
        await admin.Client.DeleteAsync(Elevation, TestContext.Current.CancellationToken);
    }

    /// <summary>The user's access on now. Others in the shared database may have some on too.</summary>
    private static async Task<List<JsonElement>> ActiveOf(HttpClient reader, AuthenticatedClient user)
    {
        var active = await reader.GetFromJsonAsync<JsonElement>($"{Elevations}/active", TestContext.Current.CancellationToken);
        return [.. active.EnumerateArray().Where(e => e.GetProperty("person").GetProperty("id").GetString() == user.UserId)];
    }

    private static Task<List<JsonElement>> HistoryOf(HttpClient reader, AuthenticatedClient user, string query = "", string? filter = null) =>
        History(reader, query, filter is null ? $"person={user.UserId}" : $"person={user.UserId},{filter}");

    private static async Task<List<JsonElement>> History(HttpClient reader, string query, string filter)
    {
        var page = await reader.GetFromJsonAsync<JsonElement>(
            $"{Elevations}/history?filter={Uri.EscapeDataString(filter)}{query}", TestContext.Current.CancellationToken);
        return [.. page.GetProperty("items").EnumerateArray()];
    }

    private static IEnumerable<string?> Reasons(IEnumerable<JsonElement> elevations) =>
        elevations.Select(e => e.GetProperty("reason").GetString());
}
