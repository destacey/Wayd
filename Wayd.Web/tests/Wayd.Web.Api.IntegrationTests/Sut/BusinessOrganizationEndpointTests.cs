using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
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
/// Business organizations over HTTP against SQL Server: the feature flag and the two permissions that gate them, the
/// root startup creates, and a move read back on both sides of its day and in both parents' activity.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class BusinessOrganizationEndpointTests(WaydSqlServerApiFactory factory) : IAsyncLifetime
{
    private const string Route = "/api/business-organizations";

    private static readonly string _view = ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.BusinessOrganizations);
    private static readonly string _manage = ApplicationPermission.NameFor(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations);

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

    private static async Task<JsonElement> GetJson(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private static async Task<string> RootId(HttpClient client) =>
        (await GetJson(client, $"{Route}/tree")).GetProperty("organizations")[0].GetProperty("id").GetString()!;

    private static string NewCode() => $"B{Guid.NewGuid():N}"[..8].ToUpperInvariant();

    private static async Task<string> Create(HttpClient client, string code, string parentId)
    {
        var response = await client.PostAsJsonAsync(Route, new { name = code, code, parentId, startsOn = "2026-01-01" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("id").GetString()!;
    }

    private static string? ParentIn(JsonElement tree, string id) =>
        tree.GetProperty("organizations").EnumerateArray().Single(o => o.GetProperty("id").GetString() == id).GetProperty("parentId").GetString();

    [Fact]
    public async Task BothAreas_AreNotFound_WhileTheFlagIsOff()
    {
        // Arrange
        await SetFlag(false);
        var user = await _factory.CreateAuthenticatedClient(_view, _manage);

        // Act
        var tree = await user.Client.GetAsync($"{Route}/tree", TestContext.Current.CancellationToken);
        var labels = await user.Client.GetAsync("/api/business-organization-level-labels", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, tree.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, labels.StatusCode);
    }

    [Fact]
    public async Task Permissions_ViewReadsAndManageChanges()
    {
        // Arrange
        var viewer = await _factory.CreateAuthenticatedClient(_view);
        var stranger = await _factory.CreateAuthenticatedClient();
        var rootId = await RootId(viewer.Client);

        // Act
        var strangerReads = await stranger.Client.GetAsync($"{Route}/tree", TestContext.Current.CancellationToken);
        var viewerCreates = await viewer.Client.PostAsJsonAsync(
            Route, new { name = "New", code = NewCode(), parentId = rootId, startsOn = "2026-01-01" }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, strangerReads.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, viewerCreates.StatusCode);
    }

    [Fact]
    public async Task Move_ShowsOnBothSidesOfItsDay_AndInBothParentsActivity()
    {
        // Arrange
        var user = await _factory.CreateAuthenticatedClient(_view, _manage);
        var rootId = await RootId(user.Client);
        var from = await Create(user.Client, NewCode(), rootId);
        var to = await Create(user.Client, NewCode(), rootId);
        var moving = await Create(user.Client, NewCode(), from);

        // Act
        var moved = await user.Client.PostAsJsonAsync($"{Route}/{moving}/move", new { parentId = to, effectiveOn = "2031-07-01" }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        Assert.Equal(from, ParentIn(await GetJson(user.Client, $"{Route}/tree?asAt=2031-06-30"), moving));
        Assert.Equal(to, ParentIn(await GetJson(user.Client, $"{Route}/tree?asAt=2031-07-01"), moving));
        foreach (var parent in new[] { from, to })
        {
            var entries = (await GetJson(user.Client, $"{Route}/{parent}/activities")).GetProperty("items").EnumerateArray().ToList();
            var entry = Assert.Single(entries, e => e.GetProperty("eventType").GetString() == "BusinessOrganizationMovedEvent");
            Assert.True(entry.GetProperty("isRelated").GetBoolean());
            Assert.Equal(moving, entry.GetProperty("raisedOn").GetProperty("id").GetString());
        }
    }

    [Fact]
    public async Task Changes_AreRefusedWithTheReason()
    {
        // Arrange
        var user = await _factory.CreateAuthenticatedClient(_view, _manage);
        var rootId = await RootId(user.Client);
        var code = NewCode();
        var parent = await Create(user.Client, code, rootId);
        await Create(user.Client, NewCode(), parent);

        // Act
        var duplicate = await user.Client.PostAsJsonAsync(Route, new { name = "Copy", code, parentId = rootId, startsOn = "2026-01-01" }, TestContext.Current.CancellationToken);
        var deleteRoot = await user.Client.DeleteAsync($"{Route}/{rootId}", TestContext.Current.CancellationToken);
        var deleteParent = await user.Client.DeleteAsync($"{Route}/{parent}", TestContext.Current.CancellationToken);
        var missing = await user.Client.DeleteAsync($"{Route}/{Guid.NewGuid()}", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Contains("already has this code", await duplicate.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.BadRequest, deleteRoot.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, deleteParent.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task APlace_CanBeCorrectedCanceledEndedAndReinstated()
    {
        // Arrange
        var user = await _factory.CreateAuthenticatedClient(_view, _manage);
        var ct = TestContext.Current.CancellationToken;
        var rootId = await RootId(user.Client);
        var parent = await Create(user.Client, NewCode(), rootId);
        var id = await Create(user.Client, NewCode(), rootId);
        await user.Client.PostAsJsonAsync($"{Route}/{id}/move", new { parentId = parent, effectiveOn = "2031-07-01" }, ct);
        async Task<List<JsonElement>> ReadPeriods() => [.. (await GetJson(user.Client, $"{Route}/{id}")).GetProperty("parentPeriods").EnumerateArray()];
        var periodId = (await ReadPeriods())[1].GetProperty("id").GetString();

        // Act
        var corrected = await user.Client.PutAsJsonAsync($"{Route}/{id}/parent-periods/{periodId}", new { parentId = parent, start = "2031-08-01" }, ct);
        var afterCorrection = await ReadPeriods();
        var unknownPeriod = await user.Client.DeleteAsync($"{Route}/{id}/parent-periods/{Guid.NewGuid()}", ct);
        var canceled = await user.Client.DeleteAsync($"{Route}/{id}/parent-periods/{periodId}", ct);
        var noDay = await user.Client.PostAsJsonAsync($"{Route}/{id}/end", new { }, ct);
        var ended = await user.Client.PostAsJsonAsync($"{Route}/{id}/end", new { lastDay = "2026-02-01" }, ct);
        var endCorrected = await user.Client.PutAsJsonAsync($"{Route}/{id}/end", new { lastDay = "2026-03-01" }, ct);
        var endedDetails = await GetJson(user.Client, $"{Route}/{id}");
        var reinstated = await user.Client.PostAsync($"{Route}/{id}/reinstate", null, ct);

        // Assert
        Assert.All([corrected, canceled, ended, endCorrected, reinstated], r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal("2031-07-31", afterCorrection[0].GetProperty("end").GetString());
        Assert.Equal(HttpStatusCode.NotFound, unknownPeriod.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noDay.StatusCode);
        Assert.Equal("Ended", endedDetails.GetProperty("state").GetString());
        Assert.Equal("2026-03-01", endedDetails.GetProperty("endsOn").GetString());
        Assert.Equal(JsonValueKind.Null, Assert.Single(await ReadPeriods()).GetProperty("end").ValueKind);
    }

    private async Task<JsonElement> Import(HttpClient client, bool validateOnly, params string[] rows)
    {
        var ct = TestContext.Current.CancellationToken;
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(
            string.Join('\n', rows.Prepend("ImportId,Code,Name,Description,LevelLabel,ParentCode,StartsOn,EndsOn"))));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(file, "file", "business-organizations.csv");

        var response = await client.PostAsync($"{Route}/import?validateOnly={validateOnly}", form, ct);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(ct));
        var runId = (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        await ImportRuns.WaitFor(_factory.Services, runId);
        return await GetJson(client, $"/api/imports/{runId}");
    }

    [Fact]
    public async Task Import_CreatesATreeFromRowsInAnyOrder_WithItsActivity()
    {
        // Arrange
        var user = await _factory.CreateAuthenticatedClient(_view, _manage);
        var (parent, child) = (NewCode(), NewCode());
        string[] rows = [$"c,{child},Sales,,,{parent.ToLowerInvariant()},2026-03-01,2026-06-30", $"p,{parent},EMEA,,,,2026-01-01,"];

        // Act
        var check = await Import(user.Client, validateOnly: true, rows);
        var afterCheck = await GetJson(user.Client, $"{Route}/tree?asAt=2026-04-01");
        var run = await Import(user.Client, validateOnly: false, rows);

        // Assert
        Assert.Equal("Succeeded", check.GetProperty("status").GetString());
        Assert.DoesNotContain(afterCheck.GetProperty("organizations").EnumerateArray(), o => o.GetProperty("code").GetString() == parent);
        Assert.Equal("Succeeded", run.GetProperty("status").GetString());
        var tree = (await GetJson(user.Client, $"{Route}/tree?asAt=2026-04-01")).GetProperty("organizations").EnumerateArray().ToList();
        var imported = Assert.Single(tree, o => o.GetProperty("code").GetString() == child);
        Assert.Equal(tree.Single(o => o.GetProperty("code").GetString() == parent).GetProperty("id").GetString(), imported.GetProperty("parentId").GetString());
        var activity = (await GetJson(user.Client, $"{Route}/{imported.GetProperty("id").GetString()}/activities")).GetProperty("items").EnumerateArray();
        Assert.Equal(["BusinessOrganizationCreatedEvent", "BusinessOrganizationEndedEvent"], activity.Select(e => e.GetProperty("eventType").GetString()).Order());
    }

    [Fact]
    public async Task Import_CreatesNothing_AndSaysWhichRow_WhenOneIsRejected()
    {
        // Arrange
        var user = await _factory.CreateAuthenticatedClient(_view, _manage);
        var code = NewCode();

        // Act
        var run = await Import(user.Client, validateOnly: false, $"good,{code},EMEA,,,,2026-01-01,", $"bad,{NewCode()},Lost,,,NOWHERE,2026-01-01,");

        // Assert
        Assert.Equal("Failed", run.GetProperty("status").GetString());
        var rows = (await GetJson(user.Client, $"/api/imports/{run.GetProperty("id").GetString()}/rows")).GetProperty("items").EnumerateArray();
        Assert.Contains("NOWHERE", rows.Single(r => r.GetProperty("importId").GetString() == "bad").GetProperty("error").GetString());
        var tree = await GetJson(user.Client, $"{Route}/tree?asAt=2026-04-01");
        Assert.DoesNotContain(tree.GetProperty("organizations").EnumerateArray(), o => o.GetProperty("code").GetString() == code);
    }

    [Fact]
    public async Task ALabel_IsCountedAndCannotBeDeletedWhileInUse()
    {
        // Arrange
        const string labels = "/api/business-organization-level-labels";
        var user = await _factory.CreateAuthenticatedClient(_view, _manage);
        var name = $"Division {Guid.NewGuid():N}";
        var created = await user.Client.PostAsJsonAsync(labels, new { name }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var label = (await GetJson(user.Client, labels)).EnumerateArray().Single(l => l.GetProperty("name").GetString() == name);
        var labelId = label.GetProperty("id").GetString();
        var organization = await Create(user.Client, NewCode(), await RootId(user.Client));

        // Act
        var given = await user.Client.PutAsJsonAsync($"{Route}/{organization}", new { name = "Sales", code = NewCode(), levelLabelId = labelId }, TestContext.Current.CancellationToken);
        var deleted = await user.Client.DeleteAsync($"{labels}/{labelId}", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, given.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, deleted.StatusCode);
        var counted = (await GetJson(user.Client, labels)).EnumerateArray().Single(l => l.GetProperty("id").GetString() == labelId);
        Assert.Equal(1, counted.GetProperty("organizationCount").GetInt32());
    }
}
