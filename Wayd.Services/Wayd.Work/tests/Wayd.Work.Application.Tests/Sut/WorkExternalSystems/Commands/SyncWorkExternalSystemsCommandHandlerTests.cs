using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using NodaTime;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Interfaces.AppIntegrations;
using Wayd.Common.Domain.Models;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkExternalSystems.Commands;
using Wayd.Work.Domain.Models;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkExternalSystems.Commands;

public sealed class SyncWorkExternalSystemsCommandHandlerTests : IDisposable
{
    private static readonly Instant Earlier = Instant.FromUtc(2026, 1, 15, 9, 0, 0);
    private static readonly Instant AsOf = Earlier.Plus(Duration.FromHours(1));

    private static readonly ExternalLinkTemplates Templates = new("https://dev.azure.com/contoso/_workitems/edit/{externalId}", null, null);

    private readonly FakeWorkDbContext _workDbContext = new();
    private readonly SyncWorkExternalSystemsCommandHandler _handler;

    public SyncWorkExternalSystemsCommandHandlerTests()
    {
        _handler = new SyncWorkExternalSystemsCommandHandler(_workDbContext, Mock.Of<ILogger<SyncWorkExternalSystemsCommandHandler>>());
    }

    public void Dispose() => _workDbContext.Dispose();

    [Fact]
    public async Task Handle_CreatesMissingCopiesAndRefreshesStaleOnes()
    {
        // Arrange
        var stale = new SourceSystem(Guid.CreateVersion7(), Connector.AzureDevOps, "org-1", "Contoso", ExternalLinkTemplates.None);
        _workDbContext.AddWorkExternalSystem(new WorkExternalSystem(stale, Earlier));
        var missing = new SourceSystem(Guid.CreateVersion7(), Connector.Entra, "tenant-1", "tenant-1", ExternalLinkTemplates.None);
        var current = stale with { Name = "Fabrikam", LinkTemplates = Templates };

        // Act
        var result = await _handler.Handle(new SyncWorkExternalSystemsCommand([current, missing], AsOf), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _workDbContext.WorkExternalSystems.Should().HaveCount(2);
        var refreshed = _workDbContext.WorkExternalSystems.Single(s => s.Id == stale.Id);
        refreshed.Name.Should().Be("Fabrikam");
        refreshed.LinkTemplates.Should().Be(Templates);
        refreshed.Watermarks.Details.Should().Be(AsOf);
        _workDbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_LeavesACopyHoldingANewerChange()
    {
        // Arrange
        var source = new SourceSystem(Guid.CreateVersion7(), Connector.AzureDevOps, "org-1", "Fabrikam", Templates);
        _workDbContext.AddWorkExternalSystem(new WorkExternalSystem(source, AsOf.Plus(Duration.FromMinutes(1))));

        // Act
        await _handler.Handle(new SyncWorkExternalSystemsCommand([source with { Name = "Contoso" }], AsOf), TestContext.Current.CancellationToken);

        // Assert
        _workDbContext.WorkExternalSystems.Single().Name.Should().Be("Fabrikam");
        _workDbContext.SaveChangesCallCount.Should().Be(0);
    }

    private sealed record SourceSystem(Guid Id, Connector Connector, string SystemId, string Name, ExternalLinkTemplates LinkTemplates) : ISimpleExternalSystem;
}
