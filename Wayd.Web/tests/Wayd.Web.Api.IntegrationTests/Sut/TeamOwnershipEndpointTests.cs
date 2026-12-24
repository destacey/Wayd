using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.FeatureManagement.Commands;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Web.Api.IntegrationTests.Infrastructure;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// A team graph's owning business organization over HTTP against SQL Server: set on create, inherited beneath, changed,
/// corrected and handed to a successor, and read by someone who can view teams but not business organizations.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class TeamOwnershipEndpointTests(WaydSqlServerApiFactory factory) : IAsyncLifetime
{
    private const string Organizations = "/api/business-organizations";
    private const string Teams = "/api/organization/teams";
    private const string TeamsOfTeams = "/api/organization/teams-of-teams";

    private static readonly string _viewOrganizations = ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.BusinessOrganizations);
    private static readonly string _manageOrganizations = ApplicationPermission.NameFor(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations);
    private static readonly string _viewTeams = ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.Teams);
    private static readonly string _createTeams = ApplicationPermission.NameFor(ApplicationAction.Create, ApplicationResource.Teams);
    private static readonly string _updateTeams = ApplicationPermission.NameFor(ApplicationAction.Update, ApplicationResource.Teams);
    private static readonly string _placeTeams = ApplicationPermission.NameFor(ApplicationAction.ManageTeamMemberships, ApplicationResource.Teams);

    private readonly WaydSqlServerApiFactory _factory = factory;

    public async ValueTask InitializeAsync() => await SetFlag(true);

    public async ValueTask DisposeAsync() => await SetFlag(false);

    private async Task SetFlag(bool enabled)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ActAsHarnessAdministrator();
        var flagId = await scope.ServiceProvider.GetRequiredService<IFeatureManagementDbContext>().FeatureFlags
            .Where(f => f.Name == FeatureFlags.Names.BusinessOrganizations)
            .Select(f => f.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
        var toggled = await scope.ServiceProvider.GetRequiredService<IDispatcher>().Send(
            new ToggleFeatureFlagCommand(flagId, enabled), TestContext.Current.CancellationToken);
        Assert.True(toggled.IsSuccess, toggled.IsFailure ? toggled.Error : null);
    }

    private async Task<HttpClient> Administrator() =>
        (await _factory.CreateAuthenticatedClient(_viewOrganizations, _manageOrganizations, _viewTeams, _createTeams, _updateTeams, _placeTeams)).Client;

    private static string NewCode() => $"T{Guid.NewGuid():N}"[..8].ToUpperInvariant();

    private static string OwnerRoute(string teamId) => $"/api/record-owners/organization.team/{teamId}";

    private static async Task<JsonElement> GetJson(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url}: {response.StatusCode} {await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> Post(HttpClient client, string url, object body, HttpStatusCode expected)
    {
        var response = await client.PostAsJsonAsync(url, body, TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == expected, $"{url}: {response.StatusCode} {text}");
        return text.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(text);
    }

    private static async Task<string> CreateOrganization(HttpClient client)
    {
        var rootId = (await GetJson(client, $"{Organizations}/tree")).GetProperty("organizations")[0].GetProperty("id").GetString();
        var code = NewCode();
        var created = await Post(client, Organizations, new { name = code, code, parentId = rootId, startsOn = "2026-01-01" }, HttpStatusCode.Created);
        return created.GetProperty("id").GetString()!;
    }

    private static async Task<(string Id, int Key)> CreateTeam(HttpClient client, string route, string? ownerId = null, string? ownerStartsOn = null)
    {
        var code = NewCode();
        var created = await Post(
            client, route, new { name = code, code, activeDate = "2026-01-01", ownerOrganizationId = ownerId, ownerStartsOn }, HttpStatusCode.Created);
        return (created.GetProperty("id").GetString()!, created.GetProperty("key").GetInt32());
    }

    private static string? OwnerId(JsonElement team) => team.GetProperty("owner").GetProperty("organization").GetProperty("id").GetString();

    private static JsonElement Find(JsonElement list, string id) => list.EnumerateArray().Single(t => t.GetProperty("id").GetString() == id);

    [Fact]
    public async Task ATeamBeneathATeamOfTeams_ShowsItsOwner_ToAnyoneWhoCanViewTeams()
    {
        // Arrange
        var admin = await Administrator();
        var viewer = (await _factory.CreateAuthenticatedClient(_viewTeams)).Client;
        var owner = await CreateOrganization(admin);
        var top = await CreateTeam(admin, TeamsOfTeams, owner);
        var team = await CreateTeam(admin, Teams);
        await Post(admin, $"{Teams}/{team.Id}/team-memberships", new { teamId = team.Id, parentTeamId = top.Id, start = "2026-02-01" }, HttpStatusCode.NoContent);

        // Act
        var topDetails = await GetJson(viewer, $"{TeamsOfTeams}/{top.Key}");
        var teamDetails = await GetJson(viewer, $"{Teams}/{team.Key}");
        var teamInList = Find(await GetJson(viewer, Teams), team.Id);
        var topInList = Find(await GetJson(viewer, TeamsOfTeams), top.Id);
        var chart = Find((await GetJson(viewer, $"{Teams}/functional-organization-chart")).GetProperty("organization"), top.Id);
        var today = await GetJson(viewer, OwnerRoute(team.Id));
        var beforeJoining = await GetJson(viewer, $"{OwnerRoute(team.Id)}?asAt=2026-01-31");
        var openOrganization = await viewer.GetAsync($"{Organizations}/{owner}", TestContext.Current.CancellationToken);
        var ownedTeams = await viewer.GetAsync($"{Organizations}/{owner}/teams", TestContext.Current.CancellationToken);

        // Assert
        Assert.All([topDetails, teamDetails, teamInList, topInList, chart, Find(chart.GetProperty("children"), team.Id)], t => Assert.Equal(owner, OwnerId(t)));
        Assert.Equal(top.Id, teamDetails.GetProperty("owner").GetProperty("inheritedFrom").GetProperty("id").GetString());
        Assert.Equal(top.Id, today.GetProperty("setOn").GetProperty("subjectId").GetString());
        Assert.True(today.GetProperty("isInherited").GetBoolean());
        Assert.False(today.GetProperty("canAssign").GetBoolean());
        Assert.Equal(JsonValueKind.Null, beforeJoining.GetProperty("setOn").ValueKind);
        Assert.Equal(HttpStatusCode.Forbidden, openOrganization.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownedTeams.StatusCode);
    }

    [Fact]
    public async Task AnOwner_CanBeChangedAndCorrected_AndTheTeamsActivityShowsIt()
    {
        // Arrange
        var admin = await Administrator();
        var updater = (await _factory.CreateAuthenticatedClient(_viewOrganizations, _viewTeams, _updateTeams)).Client;
        var ct = TestContext.Current.CancellationToken;
        var (first, second) = (await CreateOrganization(admin), await CreateOrganization(admin));
        var team = await CreateTeam(admin, Teams, first, "2026-03-01");
        async Task<List<JsonElement>> Periods() => [.. (await GetJson(updater, OwnerRoute(team.Id))).GetProperty("periods").EnumerateArray()];

        // Act
        await Post(updater, $"{OwnerRoute(team.Id)}/change", new { organizationId = second, effectiveOn = "2031-07-01" }, HttpStatusCode.NoContent);
        var changed = await Periods();
        var corrected = await updater.PutAsJsonAsync(
            $"{OwnerRoute(team.Id)}/periods/{changed[1].GetProperty("id").GetString()}", new { organizationId = second, start = "2031-08-01" }, ct);
        var afterCorrection = await Periods();
        var unknownPeriod = await updater.PutAsJsonAsync($"{OwnerRoute(team.Id)}/periods/{Guid.NewGuid()}", new { organizationId = second, start = "2031-08-01" }, ct);

        // Assert
        Assert.Equal(["2026-03-01", "2031-07-01"], changed.Select(p => p.GetProperty("start").GetString()));
        Assert.Equal("2031-06-30", changed[0].GetProperty("end").GetString());
        Assert.Equal(HttpStatusCode.NoContent, corrected.StatusCode);
        Assert.Equal(["2026-03-01", "2031-08-01"], afterCorrection.Select(p => p.GetProperty("start").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, unknownPeriod.StatusCode);
        var activity = (await GetJson(updater, $"{Teams}/{team.Id}/activities")).GetProperty("items").EnumerateArray()
            .Select(e => e.GetProperty("eventType").GetString()).ToList();
        Assert.Equal(2, activity.Count(e => e == "RecordOwnerChangedEvent"));
        Assert.Contains("RecordOwnerPeriodCorrectedEvent", activity);
    }

    [Fact]
    public async Task Changes_AreRefusedWithTheReason()
    {
        // Arrange
        var admin = await Administrator();
        var viewer = (await _factory.CreateAuthenticatedClient(_viewTeams)).Client;
        var stranger = (await _factory.CreateAuthenticatedClient()).Client;
        var owner = await CreateOrganization(admin);
        var top = await CreateTeam(admin, TeamsOfTeams);
        var team = await CreateTeam(admin, Teams);
        await Post(admin, $"{Teams}/{team.Id}/team-memberships", new { teamId = team.Id, parentTeamId = top.Id, start = "2026-02-01" }, HttpStatusCode.NoContent);
        var change = new { organizationId = owner, effectiveOn = "2026-06-01" };
        var early = new { name = NewCode(), code = NewCode(), activeDate = "2025-01-01", ownerOrganizationId = owner };

        // Act & Assert
        await Post(viewer, $"{OwnerRoute(top.Id)}/change", change, HttpStatusCode.Forbidden);
        await Post(stranger, $"{OwnerRoute(top.Id)}/change", change, HttpStatusCode.NotFound);
        await Post(admin, $"{OwnerRoute(Guid.NewGuid().ToString())}/change", change, HttpStatusCode.NotFound);
        await Post(admin, $"{OwnerRoute(team.Id)}/change", change, HttpStatusCode.BadRequest);
        await Post(admin, $"/api/record-owners/no.such/{team.Id}/change", change, HttpStatusCode.BadRequest);
        await Post(admin, $"{OwnerRoute(top.Id)}/change", new { organizationId = owner }, HttpStatusCode.UnprocessableEntity);
        await Post(admin, Teams, early, HttpStatusCode.BadRequest);
        Assert.DoesNotContain((await GetJson(admin, Teams)).EnumerateArray(), t => t.GetProperty("code").GetString() == early.code);
    }

    [Fact]
    public async Task SettingAnOwner_NeedsToViewBusinessOrganizations()
    {
        // Arrange
        var admin = await Administrator();
        var teamsOnly = (await _factory.CreateAuthenticatedClient(_viewTeams, _createTeams, _updateTeams)).Client;
        var owner = await CreateOrganization(admin);
        var team = await CreateTeam(admin, Teams, owner);
        var periodId = (await GetJson(teamsOnly, OwnerRoute(team.Id))).GetProperty("periods")[0].GetProperty("id").GetString();

        // Act
        var today = await GetJson(teamsOnly, OwnerRoute(team.Id));
        var corrected = await teamsOnly.PutAsJsonAsync(
            $"{OwnerRoute(team.Id)}/periods/{periodId}", new { organizationId = owner, start = "2026-02-01" }, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(today.GetProperty("canAssign").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, corrected.StatusCode);
        await Post(teamsOnly, $"{OwnerRoute(team.Id)}/change", new { organizationId = owner, effectiveOn = "2026-06-01" }, HttpStatusCode.Forbidden);
        foreach (var route in new[] { Teams, TeamsOfTeams })
        {
            await Post(teamsOnly, route, new { name = NewCode(), code = NewCode(), activeDate = "2026-01-01", ownerOrganizationId = owner }, HttpStatusCode.Forbidden);
            await CreateTeam(teamsOnly, route);
        }
    }

    [Fact]
    public async Task EndingAnOwner_NeedsASuccessor_WhichTakesItsTeams()
    {
        // Arrange
        var admin = await Administrator();
        var (ending, successor) = (await CreateOrganization(admin), await CreateOrganization(admin));
        var team = await CreateTeam(admin, Teams, ending);
        async Task<IEnumerable<string?>> Owned(string organization) =>
            (await GetJson(admin, $"{Organizations}/{organization}/teams")).EnumerateArray().Select(t => t.GetProperty("id").GetString());
        var ownedBefore = await Owned(ending);

        // Act
        await Post(admin, $"{Organizations}/{ending}/end", new { lastDay = "2026-06-30" }, HttpStatusCode.BadRequest);
        await Post(admin, $"{Organizations}/{ending}/end", new { lastDay = "2026-06-30", successorId = successor }, HttpStatusCode.NoContent);

        // Assert
        Assert.Equal([team.Id], ownedBefore);
        Assert.Empty(await Owned(ending));
        Assert.Equal([team.Id], await Owned(successor));
        var lastDay = await GetJson(admin, $"{OwnerRoute(team.Id)}?asAt=2026-06-30");
        Assert.Equal(ending, lastDay.GetProperty("owner").GetProperty("id").GetString());
    }

    [Fact]
    public async Task WhileTheFlagIsOff_TeamsShowNoOwner_AndNoneCanBeSet()
    {
        // Arrange
        var admin = await Administrator();
        var owner = await CreateOrganization(admin);
        var team = await CreateTeam(admin, Teams, owner);
        await SetFlag(false);

        // Act
        var details = await GetJson(admin, $"{Teams}/{team.Key}");
        var owners = await admin.GetAsync(OwnerRoute(team.Id), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(JsonValueKind.Null, details.GetProperty("owner").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, owners.StatusCode);
        await Post(admin, Teams, new { name = NewCode(), code = NewCode(), activeDate = "2026-01-01", ownerOrganizationId = owner }, HttpStatusCode.BadRequest);
    }
}
