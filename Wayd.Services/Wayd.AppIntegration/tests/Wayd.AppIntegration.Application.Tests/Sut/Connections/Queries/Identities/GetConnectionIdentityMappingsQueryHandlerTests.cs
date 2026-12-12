using AwesomeAssertions;
using NodaTime;
using Wayd.AppIntegration.Application.Connections.Queries.Identities;
using Wayd.AppIntegration.Application.Tests.Infrastructure;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;

namespace Wayd.AppIntegration.Application.Tests.Sut.Connections.Queries.Identities;

public sealed class GetConnectionIdentityMappingsQueryHandlerTests
{
    private const string OrganizationId = "0b6e2f4a-91c3-4d58-a7e0-3f8c1d2b5a96";
    private const string OtherOrganizationId = "c47d1e93-2a0b-4f65-8e19-7b3d5c0a6f28";

    private static readonly Instant _now = Instant.FromUtc(2026, 11, 28, 12, 0, 0);

    private readonly FakeAppIntegrationDbContext _db = new();
    private readonly GetConnectionIdentityMappingsQueryHandler _sut;

    public GetConnectionIdentityMappingsQueryHandlerTests()
    {
        MapsterTestConfiguration.Ensure();
        _sut = new GetConnectionIdentityMappingsQueryHandler(_db);
    }

    [Fact]
    public async Task Handle_ListsTheMappingsOfTheConnectionsOutsideSystem_WhicheverConnectionRecordedThem()
    {
        // Arrange
        var system = ExternalSystem.Create(Connector.AzureDevOps, OrganizationId, "Contoso", "https://dev.azure.com/contoso", EventActor.System, _now);
        _db.AddExternalSystem(system);
        var earlier = Linked(system);
        var replacement = Linked(system);

        var keyedByEarlier = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, earlier.Id));
        var unkeyedOfReplacement = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, null, replacement.Id));
        var unkeyedOfEarlier = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, null, earlier.Id));
        var otherSystem = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OtherOrganizationId, earlier.Id));
        _db.AddExternalIdentityMappings([keyedByEarlier, unkeyedOfReplacement, unkeyedOfEarlier, otherSystem]);

        // Act
        var result = await _sut.Handle(new GetConnectionIdentityMappingsQuery(replacement.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Select(m => m.Id).Should().BeEquivalentTo([keyedByEarlier.Id, unkeyedOfReplacement.Id]);
    }

    [Fact]
    public async Task Handle_PersonDecidedThroughAnotherConnection_IsNotInTheUnmappedQueue()
    {
        // Arrange
        var system = ExternalSystem.Create(Connector.AzureDevOps, OrganizationId, "Contoso", "https://dev.azure.com/contoso", EventActor.System, _now);
        _db.AddExternalSystem(system);
        var earlier = Linked(system);
        var replacement = Linked(system);

        var identity = Guid.NewGuid().ToString();
        var decided = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, earlier.Id), identity);
        decided.Ignore(EventActor.System, _now);
        var notYetMerged = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, null, replacement.Id), identity);
        _db.AddExternalIdentityMappings([decided, notYetMerged]);

        // Act
        var unmapped = await _sut.Handle(new GetConnectionIdentityMappingsQuery(replacement.Id, UnmappedOnly: true), TestContext.Current.CancellationToken);
        var all = await _sut.Handle(new GetConnectionIdentityMappingsQuery(replacement.Id), TestContext.Current.CancellationToken);

        // Assert
        unmapped.Should().BeEmpty();
        all.Should().ContainSingle().Which.Id.Should().Be(decided.Id);
    }

    [Fact]
    public async Task Handle_ConnectionNotLinkedToASystem_ListsOnlyItsOwnMappings()
    {
        // Arrange
        var connection = AzureDevOpsBoardsConnection.Create(
            "Boards", null, null, new AzureDevOpsBoardsConnectionConfiguration("contoso", "pat"), true, null, EventActor.System, _now);
        _db.AddConnection(connection);

        var own = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, null, connection.Id));
        var keyed = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, connection.Id));
        _db.AddExternalIdentityMappings([own, keyed]);

        // Act
        var result = await _sut.Handle(new GetConnectionIdentityMappingsQuery(connection.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Should().ContainSingle().Which.Id.Should().Be(own.Id);
    }

    [Fact]
    public async Task Handle_UnknownConnection_ReturnsNothing()
    {
        // Arrange
        _db.AddExternalIdentityMappings([Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, Guid.CreateVersion7()))]);

        // Act
        var result = await _sut.Handle(new GetConnectionIdentityMappingsQuery(Guid.CreateVersion7()), TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeEmpty();
    }

    private AzureDevOpsBoardsConnection Linked(ExternalSystem system)
    {
        var connection = AzureDevOpsBoardsConnection.Create(
            "Boards", null, system.SystemId, new AzureDevOpsBoardsConnectionConfiguration("contoso", "pat"), true, null, EventActor.System, _now);
        connection.LinkExternalSystem(system, EventActor.System, _now).IsSuccess.Should().BeTrue();
        _db.AddConnection(connection);
        return connection;
    }

    private static ExternalIdentityMapping Mapping(ExternalIdentityScope scope, string? externalId = null) =>
        ExternalIdentityMapping.CreateUnmapped(scope, externalId ?? Guid.NewGuid().ToString(), null, "Avery Chen", null, EventActor.System, _now);
}
