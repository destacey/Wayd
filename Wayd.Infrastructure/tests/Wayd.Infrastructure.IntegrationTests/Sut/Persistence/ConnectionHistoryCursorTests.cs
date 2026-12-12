using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Domain.Events;
using Wayd.Infrastructure.DataProtection;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves a connection's history cursor round-trips through SQL Server, keyed by its connection, that a
/// token as long as the column allows is kept whole, and that the workspaces it covers are kept.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ConnectionHistoryCursorTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 11, 9, 0, 0);

    private readonly SqlServerDbContextFixture _fixture = InstallSecretProtector(fixture);

    /// <summary>Connections encrypt their configuration on save, through a protector the host installs at startup.</summary>
    private static SqlServerDbContextFixture InstallSecretProtector(SqlServerDbContextFixture fixture)
    {
        try
        {
            _ = SecretProtectorAccessor.Current;
        }
        catch (InvalidOperationException)
        {
            SecretProtectorAccessor.Set(new AesGcmSecretProtector(RandomNumberGenerator.GetBytes(32)));
        }

        return fixture;
    }

    [Fact]
    public async Task ACursor_IsSavedAndAdvancedByItsConnection()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var connection = AzureDevOpsBoardsConnection.Create(
            "Cursor", null, $"org-{Guid.NewGuid():N}", new AzureDevOpsBoardsConnectionConfiguration("contoso", "pat"), true, null, EventActor.System, Now);
        await using (var context = _fixture.CreateContext())
        {
            context.Connections.Add(connection);
            context.ConnectionHistoryCursors.Add(ConnectionHistoryCursor.Create(connection.Id, "token-1", Now));
            await context.SaveChangesAsync(ct);
        }

        var longToken = new string('t', 1024);
        var (kept, dropped, added) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        // Act
        await using (var context = _fixture.CreateContext())
        {
            var cursor = await context.ConnectionHistoryCursors.SingleAsync(c => c.ConnectionId == connection.Id, ct);
            cursor.Watermark.Should().Be("token-1");
            cursor.Cover([kept, dropped]);
            await context.SaveChangesAsync(ct);
        }

        await using (var context = _fixture.CreateContext())
        {
            var cursor = await context.ConnectionHistoryCursors.SingleAsync(c => c.ConnectionId == connection.Id, ct);
            cursor.CoveredWorkspaceIds.Should().Equal(kept, dropped);
            cursor.Advance(longToken, Now.Plus(Duration.FromMinutes(5)));
            cursor.Uncover([dropped]);
            cursor.Cover([added]);
            await context.SaveChangesAsync(ct);
        }

        // Assert
        await using var verify = _fixture.CreateContext();
        var saved = await verify.ConnectionHistoryCursors.AsNoTracking().SingleAsync(c => c.ConnectionId == connection.Id, ct);
        saved.Watermark.Should().Be(longToken);
        saved.UpdatedOn.Should().Be(Now.Plus(Duration.FromMinutes(5)));
        saved.CoveredWorkspaceIds.Should().Equal(kept, added);
    }
}
