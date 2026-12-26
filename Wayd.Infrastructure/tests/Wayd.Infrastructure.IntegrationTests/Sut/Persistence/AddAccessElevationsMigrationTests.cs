using Microsoft.EntityFrameworkCore;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Migrators.MSSQL.Migrations;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves the Add-AccessElevations migration leaves everyone who set Demand Management up able to, and nobody else.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class AddAccessElevationsMigrationTests(SqlServerDbContextFixture fixture)
{
    private const string Setup = "Permissions.DemandManagement.Manage";
    private const string Administer = "Permissions.IntakeRequests.Administer";

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Migration_GrantsSetupOnce_ToRolesThatAdministerDemandManagementOnly()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var administrator = await RoleHolding(ct, Administer);
        var alreadyGranted = await RoleHolding(ct, Administer, Setup);
        var viewer = await RoleHolding(ct, "Permissions.IntakeRequests.View");

        // Act
        await using (var context = _fixture.CreateContext())
            await context.Database.ExecuteSqlRawAsync(AddAccessElevations.GrantDemandManagementSetupSql, ct);

        // Assert
        (await ClaimsOf(administrator, ct)).Should().BeEquivalentTo([Administer, Setup]);
        (await ClaimsOf(alreadyGranted, ct)).Should().BeEquivalentTo([Administer, Setup]);
        (await ClaimsOf(viewer, ct)).Should().Equal("Permissions.IntakeRequests.View");
    }

    private async Task<string> RoleHolding(CancellationToken ct, params string[] permissions)
    {
        var roleId = Guid.NewGuid().ToString();
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO [Identity].[Roles] ([Id], [Name], [NormalizedName]) VALUES ({roleId}, {roleId}, {roleId.ToUpperInvariant()});",
            ct);
        foreach (var permission in permissions)
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO [Identity].[RoleClaims] ([RoleId], [ClaimType], [ClaimValue], [Created]) VALUES ({roleId}, 'permission', {permission}, SYSUTCDATETIME());",
                ct);
        }

        return roleId;
    }

    private async Task<List<string>> ClaimsOf(string roleId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        return await context.Database
            .SqlQuery<string>($"SELECT [ClaimValue] AS [Value] FROM [Identity].[RoleClaims] WHERE [RoleId] = {roleId}")
            .ToListAsync(ct);
    }
}
