using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Interfaces.AppIntegrations;
using Wayd.Common.Domain.Models;
using Wayd.Common.Models;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Work.Domain.Models;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves against SQL Server that a workspace reaches its outside system through the <c>ToSqlQuery</c> join on the
/// connector and system id in its reference, and that a source link built in a projection follows the system.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class WorkspaceSourceSystemTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 6, 1, 9, 0, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task SourceLink_IsBuiltFromTheSystemTheWorkspaceReferences()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var systemId = $"org-{Guid.NewGuid():N}";
        var projectId = Guid.NewGuid().ToString();
        await SeedSystem(systemId, "Contoso", ct);
        var workspace = await SeedWorkspace(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, systemId, projectId), ct);

        // Act
        var links = await ReadLinks(workspace.Id, ct);

        // Assert
        links.Workspace.Should().Be(new SourceLinkDto($"https://dev.azure.com/contoso/{projectId}", "Contoso"));
        links.WorkItem.Should().Be(new SourceLinkDto("https://dev.azure.com/contoso/_workitems/edit/42", "Contoso"));
    }

    [Fact]
    public async Task SourceLink_IsKept_WhenTheWorkspaceIsReleased()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var systemId = $"org-{Guid.NewGuid():N}";
        await SeedSystem(systemId, "Contoso", ct);
        var released = OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, systemId, Guid.NewGuid().ToString()).Release().Value;
        var workspace = await SeedWorkspace(released, ct);

        // Act
        var links = await ReadLinks(workspace.Id, ct);

        // Assert
        links.WorkItem!.Url.Should().Be("https://dev.azure.com/contoso/_workitems/edit/42");
    }

    [Fact]
    public async Task SourceLink_IsNull_WhenWorkHoldsNoCopyOfTheSystemOrThereIsNoReference()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var unknown = await SeedWorkspace(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, $"org-{Guid.NewGuid():N}", Guid.NewGuid().ToString()), ct);
        var owned = await SeedWorkspace(OwnershipInfo.CreateWaydOwned(), ct);

        // Act
        var unknownLinks = await ReadLinks(unknown.Id, ct);
        var ownedLinks = await ReadLinks(owned.Id, ct);

        // Assert
        unknownLinks.Workspace.Should().BeNull();
        unknownLinks.WorkItem.Should().BeNull();
        ownedLinks.Workspace.Should().BeNull();
    }

    [Fact]
    public async Task SourceLink_FollowsTheSystem_WithNoWorkspaceRewritten()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var systemId = $"org-{Guid.NewGuid():N}";
        var system = await SeedSystem(systemId, "Contoso", ct);
        var workspace = await SeedWorkspace(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, systemId, Guid.NewGuid().ToString()), ct);

        await using (var context = _fixture.CreateContext())
        {
            var copy = await context.WorkExternalSystems.SingleAsync(s => s.Id == system.Id, ct);
            copy.ApplyDetails("Fabrikam", Templates("fabrikam"), Now.Plus(Duration.FromMinutes(1)));
            await context.SaveChangesAsync(ct);
        }

        // Act
        var links = await ReadLinks(workspace.Id, ct);

        // Assert
        links.WorkItem.Should().Be(new SourceLinkDto("https://dev.azure.com/fabrikam/_workitems/edit/42", "Fabrikam"));
    }

    /// <summary>The projection the work item and workspace DTOs make, as their mappings write it.</summary>
    private async Task<(SourceLinkDto? Workspace, SourceLinkDto? WorkItem)> ReadLinks(Guid workspaceId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var row = await context.Workspaces
            .Where(w => w.Id == workspaceId)
            .Select(w => new
            {
                Workspace = w.SourceSystem == null ? null : SourceLinkDto.Create(w.SourceSystem.WorkspaceUrlTemplate, w.SourceSystem.SystemName, w.OwnershipInfo.ExternalId, null),
                WorkItem = w.SourceSystem == null ? null : SourceLinkDto.Create(w.SourceSystem.WorkItemUrlTemplate, w.SourceSystem.SystemName, (int?)42),
            })
            .SingleAsync(ct);

        return (row.Workspace, row.WorkItem);
    }

    private async Task<WorkExternalSystem> SeedSystem(string systemId, string name, CancellationToken ct)
    {
        var system = new WorkExternalSystem(new SourceSystem(Guid.NewGuid(), Connector.AzureDevOps, systemId, name, Templates(name.ToLowerInvariant())), Now);

        await using var context = _fixture.CreateContext();
        context.WorkExternalSystems.Add(system);
        await context.SaveChangesAsync(ct);
        return system;
    }

    private async Task<Workspace> SeedWorkspace(OwnershipInfo ownership, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var process = WorkProcess.CreateExternal($"Process {Guid.NewGuid():N}", null, Connector.AzureDevOps, Guid.NewGuid(), Now);
        context.WorkProcesses.Add(process);

        var key = new WorkspaceKey($"W{Random.Shared.Next(100_000_000, 999_999_999)}");
        var workspace = ownership.Ownership is Ownership.Owned && !ownership.HasExternalReference
            ? Workspace.Create(key, $"Workspace {Guid.NewGuid():N}", null, process.Id, Now)
            : Workspace.CreateExternal(key, $"Workspace {Guid.NewGuid():N}", null, ownership, process.Id, Now);
        context.Workspaces.Add(workspace);

        await context.SaveChangesAsync(ct);
        return workspace;
    }

    private static ExternalLinkTemplates Templates(string organization) => new(
        $"https://dev.azure.com/{organization}/_workitems/edit/{{externalId}}",
        $"https://dev.azure.com/{organization}/{{externalId}}",
        null);

    private sealed record SourceSystem(Guid Id, Connector Connector, string SystemId, string Name, ExternalLinkTemplates LinkTemplates) : ISimpleExternalSystem;
}
