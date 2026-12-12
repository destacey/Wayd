using Wayd.Common.Domain.Events;
using AwesomeAssertions;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.ProductManagement.Domain.Models;
using NodaTime;
using Wayd.Common.Domain.Events.ProductManagement;
using Wayd.ProductManagement.Application.Products.Commands;
using Wayd.ProductManagement.Application.Tests.Infrastructure;

namespace Wayd.ProductManagement.Application.Tests.Sut.Products.Commands;

/// <summary>
/// Deleting a product node. The aggregate raises the event and refuses; the handler owns the two
/// queries it refuses on, and performs the delete itself.
/// </summary>
public sealed class RemoveProductCommandHandlerTests : ProductCommandTestBase
{
    private RemoveProductCommandHandler CreateSut() =>
        new(DbContext, DbContext, CurrentUser.Object, Logger<RemoveProductCommandHandler>(), DateTimeProvider.Object);

    private Incident SeedIncident(IReadOnlyCollection<Guid> productIds, IReadOnlyCollection<Guid>? releaseIds = null)
    {
        var incident = Incident.Create(
            "Checkout unavailable", null, null, ActingEmployeeId, Guid.CreateVersion7(), Now, null, null,
            productIds, Status("Open", StatusCategory.Active, ProductStatusAlias.Open), EventActor.System, Now,
            ActingEmployeeId, ActingEmployeeId, releaseIds).Value;
        DbContext.AddIncident(incident);
        return incident;
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenAReleaseIsForTheProduct()
    {
        // Arrange
        var product = SeedProduct();
        SeedRelease(product.Id);
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("This product has releases and cannot be removed.");
        DbContext.Products.Should().ContainSingle();
        DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenAnIncidentNamesTheProduct()
    {
        // Arrange
        var product = SeedProduct();
        SeedIncident([product.Id]);
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Incidents name this product as affected, so it cannot be removed. Remove it from them first.");
        DbContext.Products.Should().ContainSingle();
        DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRemoveTheProduct()
    {
        // Arrange
        var product = SeedProduct();
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        DbContext.Products.Should().BeEmpty();
        DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldRemoveOnlyThatProductsStatusHistory()
    {
        // Arrange — the history table has no foreign key to the product, so nothing cascades to it.
        var product = SeedProduct();
        var other = SeedProduct("Billing");
        DbContext.AddStatusTransitions(product.DrainStatusTransitions());
        DbContext.AddStatusTransitions(other.DrainStatusTransitions());
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        DbContext.StatusTransitions.Should().NotContain(t => t.RecordId == product.Id);
        DbContext.StatusTransitions.Should().Contain(t => t.RecordId == other.Id);
    }

    [Fact]
    public async Task Handle_ShouldKeepTheStatusHistory_WhenRefused()
    {
        // Arrange
        var parent = SeedProduct();
        SeedProduct("Child", parentId: parent.Id);
        DbContext.AddStatusTransitions(parent.DrainStatusTransitions());
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(parent.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        DbContext.StatusTransitions.Should().Contain(t => t.RecordId == parent.Id);
    }

    [Fact]
    public async Task Handle_ShouldRaiseTheRemovedEvent()
    {
        // Arrange
        var product = SeedProduct();
        var sut = CreateSut();

        // Act
        await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        product.DomainEvents.OfType<ProductRemovedEvent>().Should().ContainSingle();
    }

    [Fact]
    public async Task Handle_ShouldRefuseAProductWithChildren()
    {
        // Arrange
        var parent = SeedProduct("Suite");
        SeedProduct("Checkout", parent.Id);
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(parent.Id), TestContext.Current.CancellationToken);

        // Assert
        // Deleting it would orphan the subtree, since a child holds its parent by id.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("This product has child products and cannot be removed. Move or remove them first.");
        DbContext.Products.Should().HaveCount(2);
        DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuseAProductWithReleases()
    {
        // Arrange
        var product = SeedProduct();
        SeedVersion(product.Id);
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("This product has versions and cannot be removed.");
        DbContext.Products.Should().ContainSingle();
    }

    [Fact]
    public async Task Handle_ShouldRefuseAProductWithADependency_EvenAnEndedOne()
    {
        // Arrange
        var identity = SeedProduct("Identity");
        var web = SeedProduct("Storefront Web");
        SeedDependency(web, identity.Id, endsOn: Today.PlusDays(-1));
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(web.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("This product has dependencies on other products recorded and cannot be removed.");
        DbContext.Products.Should().HaveCount(2);
        DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuseAProductOthersDependOn()
    {
        // Arrange
        var identity = SeedProduct("Identity");
        var web = SeedProduct("Storefront Web");
        SeedDependency(web, identity.Id);
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(identity.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Other products have dependencies on this product recorded, so it cannot be removed.");
        DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRaiseNoEvent_WhenRefused()
    {
        // Arrange
        var parent = SeedProduct("Suite");
        SeedProduct("Checkout", parent.Id);
        var sut = CreateSut();

        // Act
        await sut.Handle(new RemoveProductCommand(parent.Id), TestContext.Current.CancellationToken);

        // Assert
        // The aggregate is still tracked, so a lingering event would be published by the next save of
        // any other change.
        parent.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldIgnoreChildrenOfOtherProducts()
    {
        // Arrange
        var product = SeedProduct("Checkout");
        var otherParent = SeedProduct("Suite");
        SeedProduct("Search", otherParent.Id);
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenTheProductDoesNotExist()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(
            new RemoveProductCommand(Guid.CreateVersion7()), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product not found.");
    }

    [Fact]
    public async Task Handle_ShouldDeleteAFreeTagOnlyTheRemovedProductCarried()
    {
        // Arrange
        var product = SeedProduct();
        var free = SeedFreeTag();
        product.Tag(free, null, EventActor.System, Now);
        product.ClearDomainEvents();
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        // The product goes first, in its own save; the clean-up then finds nothing carrying the tag.
        result.IsSuccess.Should().BeTrue();
        DbContext.ProductTags.Should().NotContain(free);
        DbContext.SaveChangesCallCount.Should().Be(2);
    }

    [Fact]
    public async Task Handle_ShouldKeepAFreeTagAnotherProductCarries()
    {
        // Arrange
        var product = SeedProduct();
        var other = SeedProduct("Billing");
        var free = SeedFreeTag();
        product.Tag(free, null, EventActor.System, Now);
        other.Tag(free, null, EventActor.System, Now);
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(new RemoveProductCommand(product.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        DbContext.ProductTags.Should().Contain(free);
    }
}
