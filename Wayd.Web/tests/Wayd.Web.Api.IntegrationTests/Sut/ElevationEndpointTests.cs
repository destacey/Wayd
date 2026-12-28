using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Wayd.Common.Application.Identity.Tokens;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Identity;
using Wayd.Common.Models;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Web.Api.IntegrationTests.Infrastructure;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// Drives timed admin access through HTTP, with a private roadmap as the hidden record: nobody sees it on their role
/// alone, elevating shows it in every browser and to no token, and it is hidden again once the time is up.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class ElevationEndpointTests(WaydSqlServerApiFactory factory)
{
    private const string Elevation = "/api/user-management/elevation";
    private const string Roadmaps = "/api/planning/roadmaps";

    private static readonly string ViewRoadmaps = ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.Roadmaps);
    private static readonly string CreateRoadmaps = ApplicationPermission.NameFor(ApplicationAction.Create, ApplicationResource.Roadmaps);
    private static readonly string AdministerRoadmaps = ApplicationPermissions.PermissionFor(ElevationArea.Roadmaps)!;
    private static readonly string AdministerStoryMaps = ApplicationPermissions.PermissionFor(ElevationArea.StoryMaps)!;

    private readonly WaydSqlServerApiFactory _factory = factory;

    [Fact]
    public async Task APrivateRoadmap_IsHiddenFromAnAdministrator_UntilTheyElevateRoadmaps()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var roadmapId = await PrivateRoadmap();
        var admin = await Administrator();

        // Act
        var before = await Sees(admin.Client, roadmapId);
        await admin.Client.Elevate(ElevationArea.StoryMaps);
        var withAnotherArea = await Sees(admin.Client, roadmapId);
        var added = await admin.Client.PostAsJsonAsync($"{Elevation}/areas", new { areas = new[] { "Roadmaps" } }, ct);
        var elevated = await Sees(admin.Client, roadmapId);
        var ended = await admin.Client.DeleteAsync(Elevation, ct);
        var after = await Sees(admin.Client, roadmapId);

        // Assert
        added.StatusCode.Should().Be(HttpStatusCode.OK, await added.Content.ReadAsStringAsync(ct));
        ended.StatusCode.Should().Be(HttpStatusCode.NoContent);
        before.Should().Be((false, HttpStatusCode.NotFound));
        withAnotherArea.Should().Be((false, HttpStatusCode.NotFound));
        elevated.Should().Be((true, HttpStatusCode.OK));
        after.Should().Be((false, HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task AnElevatedAdministrator_CanManageAPrivateRoadmapTheyDoNotOwn()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var roadmapId = await PrivateRoadmap();
        var admin = await Administrator();
        var request = new { roadmapId, colors = new[] { new { color = "#4096FF", name = "On track", order = 1, isDefault = true } } };

        // Act
        var before = await admin.Client.PutAsJsonAsync($"{Roadmaps}/{roadmapId}/colors", request, ct);
        await admin.Client.Elevate(ElevationArea.Roadmaps);
        var elevated = await admin.Client.PutAsJsonAsync($"{Roadmaps}/{roadmapId}/colors", request, ct);

        // Assert
        before.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        elevated.StatusCode.Should().Be(HttpStatusCode.NoContent, await elevated.Content.ReadAsStringAsync(ct));
    }

    [Fact]
    public async Task Elevation_AppliesInTheUsersOtherBrowser_AndEndsInBoth()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var roadmapId = await PrivateRoadmap();
        var admin = await Administrator();
        var otherBrowser = await SignInAgain(admin);

        // Act
        await admin.Client.Elevate(ElevationArea.Roadmaps);
        var whileElevated = await Sees(otherBrowser, roadmapId);
        await otherBrowser.DeleteAsync(Elevation, ct);
        var afterEnding = await Sees(admin.Client, roadmapId);

        // Assert
        whileElevated.Should().Be((true, HttpStatusCode.OK));
        afterEnding.Should().Be((false, HttpStatusCode.NotFound));
    }

    [Theory]
    [InlineData("Read")]
    [InlineData("Write")]
    public async Task APersonalAccessToken_SeesNoMoreWhileItsUserIsElevated_AndCannotElevate(string scope)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var roadmapId = await PrivateRoadmap();
        var admin = await Administrator();
        var token = await TokenOf(admin, scope);

        // Act
        var start = await token.PostAsJsonAsync(Elevation, StartRequest("Roadmaps"), ct);
        await admin.Client.Elevate(ElevationArea.Roadmaps);
        var seen = await Sees(token, roadmapId);
        var end = await token.DeleteAsync(Elevation, ct);

        // Assert
        start.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        seen.Should().Be((false, HttpStatusCode.NotFound));
        end.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Sees(admin.Client, roadmapId)).Should().Be((true, HttpStatusCode.OK));
    }

    [Fact]
    public async Task Elevation_StopsApplyingAtItsEnd_WithoutANewSignIn()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var roadmapId = await PrivateRoadmap();
        var admin = await Administrator();
        await admin.Client.Elevate(ElevationArea.Roadmaps);
        var whileElevated = await Sees(admin.Client, roadmapId);

        // Act — the hour passes
        using (var scope = _factory.Services.CreateScope())
        {
            var ended = SystemClock.Instance.GetCurrentInstant() - Duration.FromSeconds(1);
            await scope.ServiceProvider.GetRequiredService<WaydDbContext>().AccessElevations
                .Where(e => e.UserId == admin.UserId)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.EndsAt, ended), ct);
        }

        var afterwards = await Sees(admin.Client, roadmapId);
        var state = await admin.Client.GetFromJsonAsync<JsonElement>(Elevation, ct);
        var again = await admin.Client.PostAsJsonAsync(Elevation, StartRequest("Roadmaps"), ct);

        // Assert
        whileElevated.Should().Be((true, HttpStatusCode.OK));
        afterwards.Should().Be((false, HttpStatusCode.NotFound));
        state.GetProperty("active").ValueKind.Should().Be(JsonValueKind.Null);
        again.StatusCode.Should().Be(HttpStatusCode.OK, "an elevation that ran out does not block the next");
    }

    [Fact]
    public async Task AUsersActivity_ShowsTheirElevations_OnlyToThemAndToWhoeverMaySeeThem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        const string viewUsers = "Permissions.Users.View";
        var admin = await _factory.CreateAuthenticatedClient(viewUsers, AdministerRoadmaps, AdministerStoryMaps);
        var colleague = await _factory.CreateAuthenticatedClient(viewUsers);
        var auditor = await _factory.CreateAuthenticatedClient(viewUsers, "Permissions.AccessElevations.View");
        await admin.Client.Elevate(ElevationArea.Roadmaps);
        await admin.Client.PostAsJsonAsync($"{Elevation}/areas", new { areas = new[] { "StoryMaps" } }, ct);
        await admin.Client.DeleteAsync(Elevation, ct);

        // Act
        var own = await Read(admin.Client);
        var seenByColleague = await Read(colleague.Client);
        var seenByAuditor = await Read(auditor.Client);
        var colleaguesFirstPage = await colleague.Client.GetFromJsonAsync<JsonElement>(
            $"/api/user-management/users/{admin.UserId}/activities?pageSize=1", ct);

        // Assert
        own.Elevations.Should().Be(3);
        seenByAuditor.Should().Be(own);
        seenByColleague.Should().Be((0, own.Total - 3), "the count does not give away that entries are hidden");
        colleaguesFirstPage.GetProperty("items").GetArrayLength().Should().Be(1, "hidden entries leave no gap in a page");

        async Task<(int Elevations, int Total)> Read(HttpClient client)
        {
            var page = await client.GetFromJsonAsync<JsonElement>($"/api/user-management/users/{admin.UserId}/activities", ct);
            var elevations = page.GetProperty("items").EnumerateArray().Count(i => i.GetProperty("eventType").GetString()!.Contains("Elevation"));
            return (elevations, page.GetProperty("totalCount").GetInt32());
        }
    }

    [Fact]
    public async Task Start_ElevatesSeveralAreasAtOnce_AndAddingOneKeepsTheEnd()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var admin = await _factory.CreateAuthenticatedClient([.. Enum.GetValues<ElevationArea>().Select(ApplicationPermissions.PermissionFor).OfType<string>()]);

        // Act
        var started = await Elevated(await admin.Client.PostAsJsonAsync(Elevation, StartRequest("DemandManagement", "Roadmaps"), ct));
        var second = await admin.Client.PostAsJsonAsync(Elevation, StartRequest("StoryMaps"), ct);
        var added = await Elevated(await admin.Client.PostAsJsonAsync($"{Elevation}/areas", new { areas = new[] { "PlanningPoker", "Roadmaps" } }, ct));
        await admin.Client.DeleteAsync(Elevation, ct);

        // Assert
        AreasOf(started).Should().Equal("Roadmaps", "DemandManagement");
        (InstantOf(started, "endsAt") - InstantOf(started, "startedAt")).Should().Be(TimeSpan.FromHours(4));
        second.StatusCode.Should().Be(HttpStatusCode.BadRequest, "one elevation is active at a time");
        AreasOf(added).Should().Equal("Roadmaps", "PlanningPoker", "DemandManagement");
        InstantOf(added, "endsAt").Should().Be(InstantOf(started, "endsAt"));

        var activity = await ActivityOf(admin);
        activity.Select(a => a.EventType).Should().BeEquivalentTo(
            nameof(ApplicationUserElevationStartedEvent), nameof(ApplicationUserElevationAreasAddedEvent), nameof(ApplicationUserElevationEndedEvent));
        activity.Single(a => a.EventType == nameof(ApplicationUserElevationStartedEvent)).Payload
            .Should().Contain("Clean up after a leaver").And.Contain("demandManagement");
    }

    [Fact]
    public async Task Start_IsRefused_ForAnAreaTheUsersRolesDoNotGrant()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var admin = await Administrator();

        // Act
        var state = await admin.Client.GetFromJsonAsync<JsonElement>(Elevation, ct);
        var response = await admin.Client.PostAsJsonAsync(Elevation, StartRequest("Roadmaps", "TimeAway"), ct);

        // Assert
        state.GetProperty("availableAreas").EnumerateArray().Select(a => a.GetProperty("code").GetString()).Should().Equal("Roadmaps", "StoryMaps");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(ct)).Should().Contain("Time Away");
        (await ActivityOf(admin)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("", "OneHour")]
    [InlineData("   ", "OneHour")]
    public async Task Start_WithoutAReason_IsRejected(string reason, string duration)
    {
        // Arrange
        var admin = await Administrator();

        // Act
        var response = await admin.Client.PostAsJsonAsync(Elevation, new { areas = new[] { "Roadmaps" }, reason, duration }, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    private async Task<AuthenticatedClient> Administrator() =>
        await _factory.CreateAuthenticatedClient(await SeedEmployee(), ViewRoadmaps, AdministerRoadmaps, AdministerStoryMaps);

    private static object StartRequest(params string[] areas) => new { areas, reason = "Clean up after a leaver", duration = "FourHours" };

    /// <summary>Whether the roadmap is in the caller's list, and what opening it directly answers.</summary>
    private static async Task<(bool Listed, HttpStatusCode Opened)> Sees(HttpClient client, Guid roadmapId)
    {
        var ct = TestContext.Current.CancellationToken;
        var list = await client.GetFromJsonAsync<JsonElement>(Roadmaps, ct);
        var opened = await client.GetAsync($"{Roadmaps}/{roadmapId}", ct);
        return (list.EnumerateArray().Any(r => r.GetProperty("id").GetGuid() == roadmapId), opened.StatusCode);
    }

    private static async Task<JsonElement> Elevated(HttpResponseMessage response)
    {
        var ct = TestContext.Current.CancellationToken;
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("active");
    }

    private static IEnumerable<string?> AreasOf(JsonElement active) => active.GetProperty("areas").EnumerateArray().Select(a => a.GetString());

    private static DateTimeOffset InstantOf(JsonElement active, string property) => active.GetProperty(property).GetDateTimeOffset();

    private async Task<List<(string EventType, string Payload)>> ActivityOf(AuthenticatedClient user)
    {
        using var scope = _factory.Services.CreateScope();
        var userId = Guid.Parse(user.UserId);
        var entries = await scope.ServiceProvider.GetRequiredService<WaydDbContext>().ActivityLogs
            .AsNoTracking()
            .Where(a => a.AggregateId == userId && a.EventType.Contains("Elevation"))
            .Select(a => new { a.EventType, a.Payload })
            .ToListAsync(TestContext.Current.CancellationToken);
        return [.. entries.Select(e => (e.EventType, e.Payload))];
    }

    private async Task<HttpClient> SignInAgain(AuthenticatedClient user)
    {
        var ct = TestContext.Current.CancellationToken;
        string email;
        using (var scope = _factory.Services.CreateScope())
        {
            email = (await scope.ServiceProvider.GetRequiredService<WaydDbContext>().Users
                .Where(u => u.Id == user.UserId)
                .Select(u => u.Email)
                .SingleAsync(ct))!;
        }

        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, AuthenticatedClientExtensions.Password), ct);
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<TokenResponse>(ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    private async Task<HttpClient> TokenOf(AuthenticatedClient user, string scope)
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await user.Client.PostAsJsonAsync("/api/user-management/personal-access-tokens", new
        {
            name = $"Elevation {Guid.NewGuid():N}"[..20],
            expiresAt = SystemClock.Instance.GetCurrentInstant().Plus(Duration.FromDays(7)).ToString(),
            scope,
        }, ct);
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("token").GetString()!;

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("x-api-key", token);
        return client;
    }

    /// <summary>A private roadmap only its own, unrelated owner can see.</summary>
    private async Task<Guid> PrivateRoadmap()
    {
        var ct = TestContext.Current.CancellationToken;
        var ownerId = await SeedEmployee();
        var owner = await _factory.CreateAuthenticatedClient(ownerId, ViewRoadmaps, CreateRoadmaps);
        var response = await owner.Client.PostAsJsonAsync(Roadmaps, new
        {
            name = $"Private {Guid.NewGuid():N}"[..20],
            start = "2027-01-01",
            end = "2027-12-31",
            ownerIds = new[] { ownerId },
            visibilityId = 2,
        }, ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
    }

    private async Task<Guid> SeedEmployee()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ActAsHarnessAdministrator();
        var dbContext = scope.ServiceProvider.GetRequiredService<IWaydDbContext>();
        var now = SystemClock.Instance.GetCurrentInstant();
        var employee = Employee.Create(
            new PersonName("Roadmap", null, "Owner"),
            Guid.NewGuid().ToString("N")[..12],
            now,
            new EmailAddress(Guid.NewGuid().ToString("N")[..12] + "@acme.example"),
            jobTitle: null,
            department: null,
            officeLocation: null,
            managerId: null,
            isActive: true,
            employeeType: null,
            EventActor.System,
            now);
        dbContext.Employees.Add(employee);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee.Id;
    }
}
