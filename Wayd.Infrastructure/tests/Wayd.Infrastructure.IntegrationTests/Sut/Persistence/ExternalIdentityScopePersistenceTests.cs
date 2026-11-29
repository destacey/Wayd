using Microsoft.EntityFrameworkCore;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves <see cref="ExternalIdentityScope.Includes"/> selects the right mappings once EF translates it for SQL
/// Server, which compares system ids without regard to case. The in-memory fakes cannot show either.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ExternalIdentityScopePersistenceTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 11, 28, 12, 0, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Includes_AKnownSystem_SelectsItsMappingsAndTheConnectionsUnkeyedOnes()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var organizationId = $"org-{Guid.NewGuid():N}";
        var (connectionId, otherConnectionId) = (Guid.NewGuid(), Guid.NewGuid());

        var keyedByAnother = Unmapped(new ExternalIdentityScope(Connector.AzureDevOps, organizationId, otherConnectionId));
        var unkeyedOwn = Unmapped(new ExternalIdentityScope(Connector.AzureDevOps, null, connectionId));
        var unkeyedOfAnother = Unmapped(new ExternalIdentityScope(Connector.AzureDevOps, null, otherConnectionId));
        var otherSystem = Unmapped(new ExternalIdentityScope(Connector.AzureDevOps, $"org-{Guid.NewGuid():N}", connectionId));
        var otherConnector = Unmapped(new ExternalIdentityScope(Connector.Entra, organizationId, connectionId));
        await Seed(ct, keyedByAnother, unkeyedOwn, unkeyedOfAnother, otherSystem, otherConnector);

        var scope = new ExternalIdentityScope(Connector.AzureDevOps, organizationId.ToUpperInvariant(), connectionId);

        // Act
        var selected = await Select(scope, ct, keyedByAnother, unkeyedOwn, unkeyedOfAnother, otherSystem, otherConnector);

        // Assert
        selected.Should().BeEquivalentTo([keyedByAnother.Id, unkeyedOwn.Id]);
    }

    [Fact]
    public async Task Includes_AnUnknownSystem_SelectsOnlyTheConnectionsUnkeyedMappings()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var connectionId = Guid.NewGuid();

        var unkeyedOwn = Unmapped(new ExternalIdentityScope(Connector.AzureDevOps, null, connectionId));
        var keyedOwn = Unmapped(new ExternalIdentityScope(Connector.AzureDevOps, $"org-{Guid.NewGuid():N}", connectionId));
        var unkeyedOfAnother = Unmapped(new ExternalIdentityScope(Connector.AzureDevOps, null, Guid.NewGuid()));
        await Seed(ct, unkeyedOwn, keyedOwn, unkeyedOfAnother);

        // Act
        var selected = await Select(new ExternalIdentityScope(Connector.AzureDevOps, null, connectionId), ct, unkeyedOwn, keyedOwn, unkeyedOfAnother);

        // Assert
        selected.Should().BeEquivalentTo([unkeyedOwn.Id]);
    }

    private static ExternalIdentityMapping Unmapped(ExternalIdentityScope scope) =>
        ExternalIdentityMapping.CreateUnmapped(scope, Guid.NewGuid().ToString(), null, "Avery Chen", null, EventActor.System, Now);

    private async Task Seed(CancellationToken ct, params ExternalIdentityMapping[] mappings)
    {
        await using var context = _fixture.CreateContext();
        context.ExternalIdentityMappings.AddRange(mappings);
        await context.SaveChangesAsync(ct);
    }

    /// <summary>The ids <paramref name="scope"/> selects, among the seeded mappings only.</summary>
    private async Task<List<Guid>> Select(ExternalIdentityScope scope, CancellationToken ct, params ExternalIdentityMapping[] seeded)
    {
        var ids = seeded.Select(m => m.Id).ToList();

        await using var context = _fixture.CreateContext();
        return await context.ExternalIdentityMappings
            .Where(scope.Includes())
            .Where(m => ids.Contains(m.Id))
            .Select(m => m.Id)
            .ToListAsync(ct);
    }
}
