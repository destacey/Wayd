using System.Security.Cryptography;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.AppIntegration.Application.Connections.Commands.AzureDevOps;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models;
using Wayd.Common.Models;
using Wayd.Infrastructure.DataProtection;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Work.Application.Workspaces.Queries;
using Wayd.Work.Domain.Models;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves a connection taking over a workspace against SQL Server: the lookup of a project's existing workspace
/// translates, a deleted connection's configuration is rewritten despite the soft-delete filter, and a holder
/// changed by another save after it was read fails the take over instead of being overwritten.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ConnectionWorkspaceTakeOverTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 5, 9, 0, 0);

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
    public async Task GetExternalWorkspaces_MatchesTheOrganizationOrNoRecordedOrganization()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var systemId = $"org-{Guid.NewGuid():N}";
        var sameOrg = Guid.NewGuid().ToString();
        var noOrgRecorded = Guid.NewGuid().ToString();
        var otherOrg = Guid.NewGuid().ToString();
        var notAsked = Guid.NewGuid().ToString();

        var matched = await SeedWorkspace(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, systemId, sameOrg), ct);
        var unstamped = await SeedWorkspace(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, null, noOrgRecorded), ct);
        await SeedWorkspace(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, $"org-{Guid.NewGuid():N}", otherOrg), ct);
        await SeedWorkspace(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, systemId, notAsked), ct);

        // Act
        IReadOnlyList<ExternalWorkspaceDto> result;
        await using (var context = _fixture.CreateContext())
        {
            result = await new GetExternalWorkspacesQueryHandler(context).Handle(
                new GetExternalWorkspacesQuery(Connector.AzureDevOps, systemId, [sameOrg, noOrgRecorded, otherOrg]), ct);
        }

        // Assert
        result.Select(w => w.Id).Should().BeEquivalentTo([matched.Id, unstamped.Id]);
        var match = result.Single(w => w.Id == matched.Id);
        match.Key.Should().Be(matched.Key.Value);
        match.ExternalId.Should().Be(sameOrg);
        match.SystemId.Should().Be(systemId);
        match.Ownership.Should().Be(Ownership.Managed);
        result.Single(w => w.Id == unstamped.Id).SystemId.Should().BeNull();
    }

    [Fact]
    public async Task TakeOver_RemovesTheWorkspaceFromADeletedConnection()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var systemId = $"org-{Guid.NewGuid():N}";
        var projectId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var previous = await SeedConnection("Old", systemId, projectId, workspaceId, ct);
        await DeleteConnection(previous.Id, ct);
        var taker = await SeedConnection("New", systemId, projectId, null, ct);

        // Act
        Result result;
        await using (var context = _fixture.CreateContext())
        {
            result = await Handler(context).Handle(new TakeOverAzureDevOpsWorkspaceCommand(taker.Id, projectId, workspaceId, "DATA"), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);

        await using var verify = _fixture.CreateContext();
        var connections = await verify.AzureDevOpsBoardsConnections.IgnoreQueryFilters()
            .Where(c => c.Id == taker.Id || c.Id == previous.Id)
            .ToListAsync(ct);
        connections.Single(c => c.Id == taker.Id).Configuration.Workspaces.Single().IntegrationState!.InternalId.Should().Be(workspaceId);
        var deleted = connections.Single(c => c.Id == previous.Id);
        deleted.IsDeleted.Should().BeTrue();
        deleted.Configuration.Workspaces.Single().HasIntegration.Should().BeFalse();
    }

    [Fact]
    public async Task TakeOver_WhenTheHolderChangedAfterItWasRead_FailsAndKeepsTheOtherSave()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var systemId = $"org-{Guid.NewGuid():N}";
        var projectId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var holder = await SeedConnection("Old", systemId, projectId, workspaceId, ct);
        var taker = await SeedConnection("New", systemId, projectId, null, ct);

        await using var context = _fixture.CreateContext();
        // Tracked here first, so the handler's query hands back these instances with the row versions read now.
        await context.AzureDevOpsBoardsConnections.Where(c => c.Id == holder.Id || c.Id == taker.Id).ToListAsync(ct);

        await using (var other = _fixture.CreateContext())
        {
            var concurrent = await other.AzureDevOpsBoardsConnections.SingleAsync(c => c.Id == holder.Id, ct);
            concurrent.SetWorkspaceSync(projectId, false).IsSuccess.Should().BeTrue();
            await other.SaveChangesAsync(ct);
        }

        // Act
        var result = await Handler(context).Handle(new TakeOverAzureDevOpsWorkspaceCommand(taker.Id, projectId, workspaceId, "DATA"), ct);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(TakeOverAzureDevOpsWorkspaceCommandHandler.ConcurrentChangeError);

        await using var verify = _fixture.CreateContext();
        var connections = await verify.AzureDevOpsBoardsConnections
            .Where(c => c.Id == taker.Id || c.Id == holder.Id)
            .ToListAsync(ct);
        var held = connections.Single(c => c.Id == holder.Id).Configuration.Workspaces.Single();
        held.IntegrationState!.InternalId.Should().Be(workspaceId);
        held.IntegrationIsActive.Should().BeFalse();
        connections.Single(c => c.Id == taker.Id).Configuration.Workspaces.Single().HasIntegration.Should().BeFalse();
    }

    private static TakeOverAzureDevOpsWorkspaceCommandHandler Handler(WaydDbContext context)
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(Guid.NewGuid().ToString());
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(c => c.Now).Returns(Now);

        return new TakeOverAzureDevOpsWorkspaceCommandHandler(
            context, currentUser.Object, clock.Object, NullLogger<TakeOverAzureDevOpsWorkspaceCommandHandler>.Instance);
    }

    private async Task<AzureDevOpsBoardsConnection> SeedConnection(string name, string systemId, Guid projectId, Guid? heldWorkspaceId, CancellationToken ct)
    {
        var project = AzureDevOpsBoardsWorkspace.Create(projectId, "Data", null, Guid.NewGuid());
        if (heldWorkspaceId is not null)
            project.AddIntegrationState(IntegrationState<Guid>.Create(heldWorkspaceId.Value, true));

        var connection = AzureDevOpsBoardsConnection.Create(
            name, null, systemId, new AzureDevOpsBoardsConnectionConfiguration("contoso", "pat", workspaces: [project]), true, null, EventActor.System, Now);

        await using var context = _fixture.CreateContext();
        context.Connections.Add(connection);
        await context.SaveChangesAsync(ct);
        return connection;
    }

    private async Task DeleteConnection(Guid connectionId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        context.Connections.Remove(await context.Connections.SingleAsync(c => c.Id == connectionId, ct));
        await context.SaveChangesAsync(ct);
    }

    private async Task<Workspace> SeedWorkspace(OwnershipInfo ownership, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var process = WorkProcess.CreateExternal($"Process {Guid.NewGuid():N}", null, Connector.AzureDevOps, Guid.NewGuid(), Now);
        context.WorkProcesses.Add(process);

        var workspace = Workspace.CreateExternal(
            new WorkspaceKey($"W{Random.Shared.Next(100_000_000, 999_999_999)}"), $"Workspace {Guid.NewGuid():N}", null, ownership, process.Id, Now);
        context.Workspaces.Add(workspace);

        await context.SaveChangesAsync(ct);
        return workspace;
    }
}
