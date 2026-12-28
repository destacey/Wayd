using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.FeatureManagement.Commands;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Models;
using Wayd.Infrastructure;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Organization.Application.EmployeeCapacities;
using Wayd.Web.Api.IntegrationTests.Infrastructure;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// Who may manage a colleague's time away and see why they are away, over HTTP: a holder of the Manage Employee Time
/// Away permission, straight away and through a token, and not an administrator for being one.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class EmployeeTimeAwayEndpointTests(WaydSqlServerApiFactory factory) : IAsyncLifetime
{
    private const string Manage = "Permissions.EmployeeTimeAway.Manage";
    private const string ViewEmployees = "Permissions.Employees.View";

    private readonly WaydSqlServerApiFactory _factory = factory;

    public async ValueTask InitializeAsync() => await SetFlag(true);

    public async ValueTask DisposeAsync() => await SetFlag(false);

    [Fact]
    public async Task AHolderOfThePermission_ManagesAColleaguesTimeAway_WithoutAdminAccess()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var colleague = await SeedEmployee();
        var holder = await _factory.CreateAuthenticatedClient(await SeedEmployee(), ViewEmployees, Manage);

        // Act
        var recorded = await Record(holder.Client, colleague);
        var seen = await TimeAwayOf(holder.Client, colleague);
        var stretch = $"{Route(colleague)}/{seen.GetProperty("entries")[0].GetProperty("id").GetGuid()}";
        var changed = await holder.Client.PutAsJsonAsync(stretch, Stretch("BusinessTravel"), ct);
        var removed = await holder.Client.DeleteAsync(stretch, ct);

        // Assert
        recorded.StatusCode.Should().Be(HttpStatusCode.OK, await recorded.Content.ReadAsStringAsync(ct));
        seen.GetProperty("canManage").GetBoolean().Should().BeTrue();
        ReasonIn(seen).ValueKind.Should().NotBe(JsonValueKind.Null);
        changed.StatusCode.Should().Be(HttpStatusCode.NoContent, await changed.Content.ReadAsStringAsync(ct));
        removed.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task AnAdministrator_SeesTheDaysButNoReason_AndCannotManageThem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var colleague = await SeedEmployee();
        var holder = await _factory.CreateAuthenticatedClient(await SeedEmployee(), ViewEmployees, Manage);
        (await Record(holder.Client, colleague)).EnsureSuccessStatusCode();
        var administrator = await _factory.CreateAuthenticatedClient(await SeedEmployee(), await AdminRolePermissions());

        // Act
        await administrator.Client.Elevate(
            ElevationArea.Roadmaps, ElevationArea.StoryMaps, ElevationArea.PlanningPoker, ElevationArea.DemandManagement);
        var seen = await TimeAwayOf(administrator.Client, colleague);
        var stretch = $"{Route(colleague)}/{seen.GetProperty("entries")[0].GetProperty("id").GetGuid()}";
        var recorded = await administrator.Client.PostAsJsonAsync(Route(colleague), Stretch("Training", "2027-04-01"), ct);
        var changed = await administrator.Client.PutAsJsonAsync(stretch, Stretch("BusinessTravel"), ct);
        var removed = await administrator.Client.DeleteAsync(stretch, ct);

        // Assert
        seen.GetProperty("canManage").GetBoolean().Should().BeFalse();
        ReasonIn(seen).ValueKind.Should().Be(JsonValueKind.Null);
        foreach (var response in new[] { recorded, changed, removed })
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync(ct)).Should().Contain(TimeAwayAuthorization.NotAllowedError);
        }
    }

    [Fact]
    public async Task Startup_TakesTheOldPermissionOffTheAdminRole_AndNeverAddsTheNewOne()
    {
        // Arrange — the Admin role as the version before left it
        const string old = "Permissions.EmployeeTimeAway.Administer";
        var ct = TestContext.Current.CancellationToken;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WaydDbContext>();
            var roleId = await db.Roles.Where(r => r.Name == ApplicationRoles.Admin).Select(r => r.Id).SingleAsync(ct);
            db.RoleClaims.Add(new ApplicationRoleClaim { RoleId = roleId, ClaimType = ApplicationClaims.Permission, ClaimValue = old });
            await db.SaveChangesAsync(ct);
        }

        var before = await AdminRolePermissions();

        // Act
        await _factory.Services.InitializeDatabases(ct);
        var upgraded = await AdminRolePermissions();
        await _factory.Services.InitializeDatabases(ct);
        var restarted = await AdminRolePermissions();

        // Assert
        before.Should().Contain(old);
        upgraded.Should().BeEquivalentTo(ApplicationPermissions.Admin.Select(p => p.Name));
        restarted.Should().BeEquivalentTo(upgraded);
    }

    [Theory]
    [InlineData("Write", HttpStatusCode.OK)]
    [InlineData("Read", HttpStatusCode.Forbidden)]
    public async Task ThePermission_WorksThroughAPersonalAccessToken_WithinItsScope(string scope, HttpStatusCode recording)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var colleague = await SeedEmployee();
        var holder = await _factory.CreateAuthenticatedClient(await SeedEmployee(), ViewEmployees, Manage);
        (await Record(holder.Client, colleague)).EnsureSuccessStatusCode();
        var token = await TokenOf(holder, scope);

        // Act
        var seen = await TimeAwayOf(token, colleague);
        var recorded = await token.PostAsJsonAsync(Route(colleague), Stretch("Training", "2027-04-01"), ct);

        // Assert
        ReasonIn(seen).ValueKind.Should().NotBe(JsonValueKind.Null);
        recorded.StatusCode.Should().Be(recording);
    }

    private static string Route(Guid employeeId) => $"/api/organization/employees/{employeeId}/time-away";

    private static object Stretch(string reason, string day = "2027-03-01") => new { start = day, end = day, percentAway = 100, reason };

    private static Task<HttpResponseMessage> Record(HttpClient client, Guid employeeId) =>
        client.PostAsJsonAsync(Route(employeeId), Stretch("Training"), TestContext.Current.CancellationToken);

    private static Task<JsonElement> TimeAwayOf(HttpClient client, Guid employeeId) =>
        client.GetFromJsonAsync<JsonElement>(Route(employeeId), TestContext.Current.CancellationToken);

    private static JsonElement ReasonIn(JsonElement timeAway) => timeAway.GetProperty("entries")[0].GetProperty("reason");

    /// <summary>What startup gave the Admin role in this database.</summary>
    private async Task<string[]> AdminRolePermissions()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WaydDbContext>();
        return await db.RoleClaims
            .Where(c => c.ClaimType == ApplicationClaims.Permission
                && db.Roles.Any(r => r.Id == c.RoleId && r.Name == ApplicationRoles.Admin))
            .Select(c => c.ClaimValue!)
            .ToArrayAsync(TestContext.Current.CancellationToken);
    }

    private async Task<HttpClient> TokenOf(AuthenticatedClient user, string scope)
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await user.Client.PostAsJsonAsync("/api/user-management/personal-access-tokens", new
        {
            name = $"Time away {Guid.NewGuid():N}"[..20],
            expiresAt = SystemClock.Instance.GetCurrentInstant().Plus(Duration.FromDays(7)).ToString(),
            scope,
        }, ct);
        response.EnsureSuccessStatusCode();

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("x-api-key", (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("token").GetString()!);
        return client;
    }

    private async Task<Guid> SeedEmployee()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ActAsHarnessAdministrator();
        var dbContext = scope.ServiceProvider.GetRequiredService<IWaydDbContext>();
        var now = SystemClock.Instance.GetCurrentInstant();
        var employee = Employee.Create(
            new PersonName("Time", null, "Away"),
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

    private async Task SetFlag(bool enabled)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ActAsHarnessAdministrator();
        var flagId = await scope.ServiceProvider.GetRequiredService<IFeatureManagementDbContext>().FeatureFlags
            .Where(f => f.Name == FeatureFlags.Names.TeamCapacityManagement)
            .Select(f => f.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
        var toggled = await scope.ServiceProvider.GetRequiredService<IDispatcher>().Send(
            new ToggleFeatureFlagCommand(flagId, enabled), TestContext.Current.CancellationToken);
        toggled.IsSuccess.Should().BeTrue();
    }
}
