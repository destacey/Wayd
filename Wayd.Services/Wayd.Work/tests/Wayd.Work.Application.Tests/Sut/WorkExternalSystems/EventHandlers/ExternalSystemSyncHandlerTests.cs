using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.AppIntegration;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.AppIntegration;
using Wayd.Common.Domain.Interfaces.AppIntegrations;
using Wayd.Common.Domain.Models;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkExternalSystems.EventHandlers;
using Wayd.Work.Domain.Models;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkExternalSystems.EventHandlers;

/// <summary>
/// <see cref="ExternalSystemSyncHandler"/> keeps the Work copy of each outside system correct however the durable
/// <c>ExternalSystem*</c> events arrive: late, twice, or out of order.
/// </summary>
public sealed class ExternalSystemSyncHandlerTests : IDisposable
{
    private static readonly Instant Created = Instant.FromUtc(2026, 1, 15, 9, 0, 0);
    private static readonly Instant Renamed = Created.Plus(Duration.FromMinutes(5));

    private static readonly ExternalLinkTemplates ContosoTemplates = new("https://dev.azure.com/contoso/_workitems/edit/{externalId}", "https://dev.azure.com/contoso/{externalId}", null);
    private static readonly ExternalLinkTemplates FabrikamTemplates = new("https://dev.azure.com/fabrikam/_workitems/edit/{externalId}", "https://dev.azure.com/fabrikam/{externalId}", null);

    private readonly FakeWorkDbContext _workDbContext = new();
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly ExternalSystemSyncHandler _handler;

    public ExternalSystemSyncHandlerTests()
    {
        _handler = new ExternalSystemSyncHandler(_workDbContext, _dispatcher.Object, Mock.Of<ILogger<ExternalSystemSyncHandler>>());
    }

    public void Dispose() => _workDbContext.Dispose();

    [Fact]
    public async Task Handle_Created_WhenNoCopyExists_CreatesItFromTheSource()
    {
        // Arrange
        var source = new SourceSystem(Guid.CreateVersion7(), Connector.AzureDevOps, "org-1", "Contoso", ContosoTemplates);
        SourceReturns(source);

        // Act
        await _handler.Handle(CreatedEvent(source), TestContext.Current.CancellationToken);

        // Assert
        var copy = _workDbContext.WorkExternalSystems.Should().ContainSingle(s => s.Id == source.Id).Subject;
        copy.Connector.Should().Be(Connector.AzureDevOps);
        copy.SystemId.Should().Be("org-1");
        copy.Name.Should().Be("Contoso");
        copy.LinkTemplates.Should().Be(ContosoTemplates);
        copy.Watermarks.Should().Be(WorkExternalSystemWatermarks.At(Created));
        _workDbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_Created_WhenRedelivered_IsNoOp()
    {
        // Arrange
        var source = new SourceSystem(Guid.CreateVersion7(), Connector.AzureDevOps, "org-1", "Contoso", ContosoTemplates);
        _workDbContext.AddWorkExternalSystem(new WorkExternalSystem(source, Created));

        // Act
        await _handler.Handle(CreatedEvent(source), TestContext.Current.CancellationToken);

        // Assert
        _workDbContext.WorkExternalSystems.Should().ContainSingle();
        _workDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_DetailsUpdated_AppliesTheNameAndTemplates()
    {
        // Arrange
        var source = new SourceSystem(Guid.CreateVersion7(), Connector.AzureDevOps, "org-1", "Contoso", ContosoTemplates);
        _workDbContext.AddWorkExternalSystem(new WorkExternalSystem(source, Created));

        // Act
        await _handler.Handle(DetailsUpdatedEvent(source.Id, "Fabrikam", FabrikamTemplates, Renamed), TestContext.Current.CancellationToken);

        // Assert
        var copy = _workDbContext.WorkExternalSystems.Single();
        copy.Name.Should().Be("Fabrikam");
        copy.LinkTemplates.Should().Be(FabrikamTemplates);
        copy.Watermarks.Details.Should().Be(Renamed);
        _workDbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_DetailsUpdated_WhenOlderThanTheCopy_IsSkipped()
    {
        // Arrange
        var source = new SourceSystem(Guid.CreateVersion7(), Connector.AzureDevOps, "org-1", "Fabrikam", FabrikamTemplates);
        _workDbContext.AddWorkExternalSystem(new WorkExternalSystem(source, Renamed));

        // Act
        await _handler.Handle(DetailsUpdatedEvent(source.Id, "Contoso", ContosoTemplates, Created), TestContext.Current.CancellationToken);

        // Assert
        var copy = _workDbContext.WorkExternalSystems.Single();
        copy.Name.Should().Be("Fabrikam");
        copy.LinkTemplates.Should().Be(FabrikamTemplates);
        _workDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_DetailsUpdated_WithoutTemplates_TakesTheTemplatesFromTheSource()
    {
        // Arrange — an event raised before systems held templates.
        var id = Guid.CreateVersion7();
        _workDbContext.AddWorkExternalSystem(new WorkExternalSystem(new SourceSystem(id, Connector.AzureDevOps, "org-1", "Contoso", ExternalLinkTemplates.None), Created));
        SourceReturns(new SourceSystem(id, Connector.AzureDevOps, "org-1", "Fabrikam", FabrikamTemplates));

        // Act
        await _handler.Handle(DetailsUpdatedEvent(id, "Fabrikam", null, Renamed), TestContext.Current.CancellationToken);

        // Assert
        var copy = _workDbContext.WorkExternalSystems.Single();
        copy.Name.Should().Be("Fabrikam");
        copy.LinkTemplates.Should().Be(FabrikamTemplates);
    }

    [Fact]
    public async Task Handle_DetailsUpdated_WhenNoCopyExists_CreatesItFromTheSource()
    {
        // Arrange
        var source = new SourceSystem(Guid.CreateVersion7(), Connector.AzureDevOps, "org-1", "Fabrikam", FabrikamTemplates);
        SourceReturns(source);

        // Act
        await _handler.Handle(DetailsUpdatedEvent(source.Id, "Fabrikam", FabrikamTemplates, Renamed), TestContext.Current.CancellationToken);

        // Assert
        var copy = _workDbContext.WorkExternalSystems.Should().ContainSingle(s => s.Id == source.Id).Subject;
        copy.Watermarks.Should().Be(WorkExternalSystemWatermarks.At(Renamed));
    }

    private void SourceReturns(ISimpleExternalSystem source) =>
        _dispatcher.Setup(d => d.Send(It.Is<GetSimpleExternalSystemQuery>(q => q.Id == source.Id), It.IsAny<CancellationToken>()))
            .ReturnsAsync(source);

    private static ExternalSystemCreatedEvent CreatedEvent(ISimpleExternalSystem system) =>
        new(system.Id, system.Connector, system.SystemId, system.Name, null, system.LinkTemplates, EventActor.System, Created);

    private static ExternalSystemDetailsUpdatedEvent DetailsUpdatedEvent(Guid id, string name, ExternalLinkTemplates? templates, Instant timestamp) =>
        new(id, name, null, templates, new ExternalSystemDetails("Previous", null), EventActor.System, timestamp);

    private sealed record SourceSystem(Guid Id, Connector Connector, string SystemId, string Name, ExternalLinkTemplates LinkTemplates) : ISimpleExternalSystem;
}
