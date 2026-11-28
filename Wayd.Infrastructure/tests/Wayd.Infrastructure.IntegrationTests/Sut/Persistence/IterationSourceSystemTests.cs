using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Interfaces.AppIntegrations;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Models.Planning.Iterations;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Work.Domain.Models;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves against SQL Server that a sprint reaches its outside system and the external metadata its page is addressed
/// by through the <c>ToSqlQuery</c> join, as the sprint details query reads it.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class IterationSourceSystemTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 6, 1, 9, 0, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task SourceLink_IsBuiltFromTheSystemAndTheSprintsMetadata()
    {
        // Arrange — Azure DevOps stores the path with a leading separator
        var ct = TestContext.Current.CancellationToken;
        var systemId = $"org-{Guid.NewGuid():N}";
        var projectId = Guid.NewGuid().ToString();
        await SeedSystem(systemId, ct);
        var sprint = await SeedSprint(systemId, [("ProjectId", projectId), ("Team", "Team A"), ("Path", @"\Atlas\Release 1\Sprint 3")], ct);

        // Act
        var link = await ReadLink(sprint.Id, ct);

        // Assert
        link.Should().Be(new SourceLinkDto($"https://dev.azure.com/contoso/{projectId}/_sprints/taskboard/Team%20A/Atlas/Release%201/Sprint%203", "Contoso"));
    }

    [Fact]
    public async Task SourceLink_IsNull_WhenTheSprintHasNoTeam()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var systemId = $"org-{Guid.NewGuid():N}";
        await SeedSystem(systemId, ct);
        var sprint = await SeedSprint(systemId, [("ProjectId", Guid.NewGuid().ToString()), ("Path", @"Atlas\Sprint 3")], ct);

        // Act
        var link = await ReadLink(sprint.Id, ct);

        // Assert
        link.Should().BeNull();
    }

    private async Task<SourceLinkDto?> ReadLink(Guid sprintId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var sprint = await context.Iterations
            .Include(i => i.SourceSystem)
            .AsNoTracking()
            .SingleAsync(i => i.Id == sprintId, ct);

        return sprint.SourceSystem is { } source
            ? SourceLinkDto.Create(source.SprintUrlTemplate, source.SystemName, sprint.OwnershipInfo.ExternalId, source.LinkValues())
            : null;
    }

    private async Task SeedSystem(string systemId, CancellationToken ct)
    {
        var templates = new ExternalLinkTemplates(
            "https://dev.azure.com/contoso/_workitems/edit/{externalId}",
            "https://dev.azure.com/contoso/{externalId}",
            "https://dev.azure.com/contoso/{projectId}/_sprints/taskboard/{team}/{path}");

        await using var context = _fixture.CreateContext();
        context.WorkExternalSystems.Add(new WorkExternalSystem(new SourceSystem(Guid.NewGuid(), Connector.AzureDevOps, systemId, "Contoso", templates), Now));
        await context.SaveChangesAsync(ct);
    }

    private async Task<Iteration> SeedSprint(string systemId, (string Name, string Value)[] metadata, CancellationToken ct)
    {
        var sprint = Iteration.Create(
            $"Sprint {Guid.NewGuid():N}",
            IterationType.Sprint,
            IterationDateRange.Create(new LocalDate(2026, 6, 1), new LocalDate(2026, 6, 14)),
            null,
            OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, systemId, Random.Shared.Next(1, int.MaxValue).ToString()),
            [.. metadata.Select(m => new KeyValueObjectMetadata(Guid.Empty, m.Name, m.Value))],
            EventActor.System,
            Now);

        await using var context = _fixture.CreateContext();
        context.Iterations.Add(sprint);
        await context.SaveChangesAsync(ct);
        return sprint;
    }

    private sealed record SourceSystem(Guid Id, Connector Connector, string SystemId, string Name, ExternalLinkTemplates LinkTemplates) : ISimpleExternalSystem;
}
