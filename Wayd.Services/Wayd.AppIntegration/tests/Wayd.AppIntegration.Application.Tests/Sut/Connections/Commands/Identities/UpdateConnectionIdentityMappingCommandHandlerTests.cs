using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Moq.AutoMock;
using NodaTime;
using Wayd.AppIntegration.Application.Connections.Commands.Identities;
using Wayd.AppIntegration.Application.Persistence;
using Wayd.AppIntegration.Application.Tests.Infrastructure;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;

namespace Wayd.AppIntegration.Application.Tests.Sut.Connections.Commands.Identities;

public sealed class UpdateConnectionIdentityMappingCommandHandlerTests
{
    private const string OrganizationId = "0b6e2f4a-91c3-4d58-a7e0-3f8c1d2b5a96";
    private const string OtherOrganizationId = "c47d1e93-2a0b-4f65-8e19-7b3d5c0a6f28";

    private static readonly Instant _now = Instant.FromUtc(2026, 11, 28, 12, 0, 0);

    private readonly AutoMocker _mocker = new();
    private readonly FakeAppIntegrationDbContext _db = new();
    private readonly UpdateConnectionIdentityMappingCommandHandler _sut;

    private readonly AzureDevOpsBoardsConnection _earlier;
    private readonly AzureDevOpsBoardsConnection _replacement;

    public UpdateConnectionIdentityMappingCommandHandlerTests()
    {
        _mocker.Use<IAppIntegrationDbContext>(_db);
        _mocker.GetMock<IDateTimeProvider>().SetupGet(p => p.Now).Returns(_now);
        _mocker.GetMock<ICurrentUser>().Setup(u => u.GetUserId()).Returns(Guid.NewGuid().ToString());

        var system = ExternalSystem.Create(Connector.AzureDevOps, OrganizationId, "Contoso", "https://dev.azure.com/contoso", EventActor.System, _now);
        _db.AddExternalSystem(system);
        _earlier = Linked(system);
        _replacement = Linked(system);

        _sut = _mocker.CreateInstance<UpdateConnectionIdentityMappingCommandHandler>();
    }

    [Fact]
    public async Task Handle_MappingRecordedByAnotherConnectionToTheSameSystem_IsDecided()
    {
        // Arrange
        var mapping = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, _earlier.Id));
        _db.AddExternalIdentityMappings([mapping]);

        // Act
        var result = await _sut.Handle(Ignore(_replacement.Id, mapping.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        mapping.Status.Should().Be(ExternalIdentityMappingStatus.Ignored);
        _db.SaveChangesCallCount.Should().Be(1);
    }

    // The repoint is queued with the identity, not the decision, so it applies whatever the mapping says when it runs.
    [Fact]
    public async Task Handle_ReturnsTheDecidedIdentity()
    {
        // Arrange
        var mapping = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, _earlier.Id));
        _db.AddExternalIdentityMappings([mapping]);

        // Act
        var result = await _sut.Handle(Ignore(_earlier.Id, mapping.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new IdentityMappingDecision(Connector.AzureDevOps, mapping.ExternalId));
    }

    [Fact]
    public async Task Handle_MappingOfAnotherSystem_IsNotFound()
    {
        // Arrange
        var mapping = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OtherOrganizationId, _earlier.Id));
        _db.AddExternalIdentityMappings([mapping]);

        // Act
        var result = await _sut.Handle(Ignore(_replacement.Id, mapping.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        mapping.Status.Should().Be(ExternalIdentityMappingStatus.Unmapped);
        _db.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_AnotherConnectionsUnkeyedMapping_IsNotFound()
    {
        // Arrange
        var mapping = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, null, _earlier.Id));
        _db.AddExternalIdentityMappings([mapping]);

        // Act
        var result = await _sut.Handle(Ignore(_replacement.Id, mapping.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        mapping.Status.Should().Be(ExternalIdentityMappingStatus.Unmapped);
    }

    [Fact]
    public async Task Handle_UnknownConnection_IsNotFound()
    {
        // Arrange
        var mapping = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, _earlier.Id));
        _db.AddExternalIdentityMappings([mapping]);

        // Act
        var result = await _sut.Handle(Ignore(Guid.CreateVersion7(), mapping.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        mapping.Status.Should().Be(ExternalIdentityMappingStatus.Unmapped);
    }

    // The fake hands back the same row, so this shows only that the decision is saved a second time; reading the row
    // as the sync left it is shown against SQL Server by IdentityMappingDecisionConcurrencyTests.
    [Fact]
    public async Task Handle_RowChangedBeforeTheSave_SavesTheDecisionAgain()
    {
        // Arrange
        var mapping = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, _earlier.Id));
        _db.AddExternalIdentityMappings([mapping]);
        _db.SaveChangesExceptions.Enqueue(new DbUpdateConcurrencyException("The row changed."));

        // Act
        var result = await _sut.Handle(Ignore(_earlier.Id, mapping.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        mapping.Status.Should().Be(ExternalIdentityMappingStatus.Ignored);
        _db.SaveChangesCallCount.Should().Be(2);
    }

    [Fact]
    public async Task Handle_RowChangedBeforeBothSaves_Fails()
    {
        // Arrange
        var mapping = Mapping(new ExternalIdentityScope(Connector.AzureDevOps, OrganizationId, _earlier.Id));
        _db.AddExternalIdentityMappings([mapping]);
        _db.SaveChangesExceptions.Enqueue(new DbUpdateConcurrencyException("The row changed."));
        _db.SaveChangesExceptions.Enqueue(new DbUpdateConcurrencyException("The row changed again."));

        // Act
        var result = await _sut.Handle(Ignore(_earlier.Id, mapping.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(UpdateConnectionIdentityMappingCommandHandler.ConcurrentChangeError);
        _db.SaveChangesCallCount.Should().Be(2);
    }

    private static UpdateConnectionIdentityMappingCommand Ignore(Guid connectionId, Guid mappingId) =>
        new(connectionId, mappingId, IdentityMappingAction.Ignore, null, []);

    private AzureDevOpsBoardsConnection Linked(ExternalSystem system)
    {
        var connection = AzureDevOpsBoardsConnection.Create(
            "Boards", null, system.SystemId, new AzureDevOpsBoardsConnectionConfiguration("contoso", "pat"), true, null, EventActor.System, _now);
        connection.LinkExternalSystem(system, EventActor.System, _now).IsSuccess.Should().BeTrue();
        _db.AddConnection(connection);
        return connection;
    }

    private static ExternalIdentityMapping Mapping(ExternalIdentityScope scope) =>
        ExternalIdentityMapping.CreateUnmapped(scope, Guid.NewGuid().ToString(), null, "Avery Chen", null, EventActor.System, _now);
}
