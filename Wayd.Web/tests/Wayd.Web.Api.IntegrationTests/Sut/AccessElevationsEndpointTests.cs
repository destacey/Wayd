using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Wayd.Common.Domain.Authorization;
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
    [InlineData("filters")]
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
        await admin.Client.PostAsJsonAsync($"{Elevation}/areas", new { areas = new[] { "TimeAway" } }, ct);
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
            areas.Select(a => a.GetProperty("code").GetString()).Should().Equal("Roadmaps", "TimeAway");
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
        await StartAndEnd(admin, "From the start", "Roadmaps", "TimeAway");
        await StartAndEnd(admin, "timeAway", "Roadmaps");
        await StartAndEnd(admin, "[\"timeAway\",\"timeAway\"]", "Roadmaps");
        await Start(admin, "Added later", "Roadmaps");
        await admin.Client.PostAsJsonAsync($"{Elevation}/areas", new { areas = new[] { "TimeAway" } }, TestContext.Current.CancellationToken);
        await admin.Client.DeleteAsync(Elevation, TestContext.Current.CancellationToken);

        // Act
        var timeAway = await HistoryOf(auditor, admin, "&area=TimeAway");
        var storyMaps = await HistoryOf(auditor, admin, "&area=StoryMaps");

        // Assert
        Reasons(timeAway).Should().Equal("Added later", "From the start");
        storyMaps.Should().BeEmpty();
    }

    [Fact]
    public async Task TheHistory_IsPaged_AndFilteredByWhenItStarted()
    {
        // Arrange
        var auditor = await Auditor();
        var admin = await Administrator();
        await StartAndEnd(admin, "First", "Roadmaps");
        await StartAndEnd(admin, "Second", "Roadmaps");
        await StartAndEnd(admin, "Third", "Roadmaps");
        var all = await HistoryOf(auditor, admin);
        var second = Uri.EscapeDataString(all[1].GetProperty("startedAt").GetString()!);

        // Act
        var page = await HistoryOf(auditor, admin, "&page=2&pageSize=1");
        var from = await HistoryOf(auditor, admin, $"&from={second}");
        var to = await HistoryOf(auditor, admin, $"&to={second}");

        // Assert
        Reasons(all).Should().Equal("Third", "Second", "First");
        Reasons(page).Should().Equal("Second");
        Reasons(from).Should().Equal("Third", "Second");
        Reasons(to).Should().Equal("First");
    }

    [Fact]
    public async Task TheFilters_NameThePeopleWhoTurnedItOn()
    {
        // Arrange
        var auditor = await Auditor();
        var admin = await Administrator();
        var neverElevated = await Administrator();
        await StartAndEnd(admin, "Once", "Roadmaps");
        await StartAndEnd(admin, "Twice", "Roadmaps");

        // Act
        var filters = await auditor.GetFromJsonAsync<JsonElement>($"{Elevations}/filters", TestContext.Current.CancellationToken);

        // Assert
        var people = filters.GetProperty("people").EnumerateArray().Select(p => p.GetProperty("id").GetString()).ToList();
        people.Should().ContainSingle(id => id == admin.UserId);
        people.Should().NotContain(neverElevated.UserId);
    }

    private async Task<HttpClient> Auditor() =>
        (await _factory.CreateAuthenticatedClient("Permissions.AccessElevations.View")).Client;

    private Task<AuthenticatedClient> Administrator() => _factory.CreateAuthenticatedClient(
        [.. Enum.GetValues<ElevationArea>().Select(ApplicationPermissions.PermissionFor)]);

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

    private static async Task<List<JsonElement>> HistoryOf(HttpClient reader, AuthenticatedClient user, string filter = "")
    {
        var page = await reader.GetFromJsonAsync<JsonElement>(
            $"{Elevations}/history?userId={user.UserId}{filter}", TestContext.Current.CancellationToken);
        return [.. page.GetProperty("items").EnumerateArray()];
    }

    private static IEnumerable<string?> Reasons(IEnumerable<JsonElement> elevations) =>
        elevations.Select(e => e.GetProperty("reason").GetString());
}
