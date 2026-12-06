using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.AppIntegration.Application.Connections.Commands.Identities;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Infrastructure.DataProtection;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves an admin's identity mapping decision against SQL Server when a sync saves the same row between the
/// decision's read and its save: the row version refuses the stale save, and the decision is applied again to the
/// row as the sync left it. An in-memory fake has no row version and hands back the same instance, so it cannot.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class IdentityMappingDecisionConcurrencyTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 6, 9, 0, 0);

    private readonly SqlServerDbContextFixture _fixture = InstallSecretProtector(fixture);

    /// <summary>
    /// Connections encrypt their configuration on save, through a protector the host installs at startup. Installed
    /// here only when nothing has, so a protector another test set is never swapped from under it.
    /// </summary>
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
    public async Task Handle_WhenASyncSavedTheRowAfterItWasRead_AppliesTheDecisionToTheSyncsRow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var connection = await SeedConnection(ct);
        var mapping = ExternalIdentityMapping.CreateUnmapped(
            new ExternalIdentityScope(Connector.AzureDevOps, null, connection.Id), Guid.NewGuid().ToString(), null, "Avery Chen", null, EventActor.System, Now);
        await using (var seed = _fixture.CreateContext())
        {
            seed.ExternalIdentityMappings.Add(mapping);
            await seed.SaveChangesAsync(ct);
        }

        await using var context = _fixture.CreateContext();
        // Tracked here first, so the handler's first read hands back this instance with the row version read now.
        await context.ExternalIdentityMappings.Where(m => m.Id == mapping.Id).ToListAsync(ct);

        await using (var sync = _fixture.CreateContext())
        {
            var synced = await sync.ExternalIdentityMappings.SingleAsync(m => m.Id == mapping.Id, ct);
            synced.RefreshFromSync(null, "Avery Chen-Okafor", null, null, EventActor.Sync(null), Now.Plus(Duration.FromMinutes(1)));
            await sync.SaveChangesAsync(ct);
        }

        // Act
        var result = await Handler(context).Handle(
            new UpdateConnectionIdentityMappingCommand(connection.Id, mapping.Id, IdentityMappingAction.Ignore, null, []), ct);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);

        await using var verify = _fixture.CreateContext();
        var saved = await verify.ExternalIdentityMappings.AsNoTracking().SingleAsync(m => m.Id == mapping.Id, ct);
        saved.Status.Should().Be(ExternalIdentityMappingStatus.Ignored);
        saved.DisplayName.Should().Be("Avery Chen-Okafor", "the decision is applied to the row as the sync left it");
    }

    private static UpdateConnectionIdentityMappingCommandHandler Handler(WaydDbContext context)
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(Guid.NewGuid().ToString());
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(c => c.Now).Returns(Now.Plus(Duration.FromMinutes(2)));

        return new UpdateConnectionIdentityMappingCommandHandler(
            context, clock.Object, currentUser.Object, NullLogger<UpdateConnectionIdentityMappingCommandHandler>.Instance);
    }

    /// <summary>A connection not yet linked to its system, so it reads the mappings it recorded itself.</summary>
    private async Task<AzureDevOpsBoardsConnection> SeedConnection(CancellationToken ct)
    {
        var connection = AzureDevOpsBoardsConnection.Create(
            "Boards", null, null, new AzureDevOpsBoardsConnectionConfiguration("contoso", "pat"), true, null, EventActor.System, Now);

        await using var context = _fixture.CreateContext();
        context.Connections.Add(connection);
        await context.SaveChangesAsync(ct);
        return connection;
    }
}
