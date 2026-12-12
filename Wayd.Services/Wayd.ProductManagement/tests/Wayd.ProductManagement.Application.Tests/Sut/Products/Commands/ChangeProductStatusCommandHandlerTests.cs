using CSharpFunctionalExtensions;
using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.StatusWorkflows;
using Wayd.Common.Application.StatusWorkflows.Conditions;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ProductManagement;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.ProductManagement.Application.Products.Commands;
using Wayd.ProductManagement.Application.Tests.Infrastructure;
using Wayd.ProductManagement.Domain;

namespace Wayd.ProductManagement.Application.Tests.Sut.Products.Commands;

/// <summary>
/// Moving a product through its lifecycle. The target is resolved through the governing workflow rather
/// than loaded by id, which is what stops a caller reaching a status from some other workflow.
/// </summary>
public sealed class ChangeProductStatusCommandHandlerTests : ProductCommandTestBase
{
    private readonly Mock<IStatusResolver> _statusResolver = new();
    private readonly List<ITransitionConditionEvaluator> _evaluators = [];
    private readonly StatusWorkflow _workflow;
    private readonly WorkflowStatus _active;
    private readonly WorkflowStatus _retired;

    public ChangeProductStatusCommandHandlerTests()
    {
        ProductWorkflowOwners.Register();

        _workflow = StatusWorkflow.CreateSystem("Product Lifecycle", null, ProductWorkflowOwners.Product.Key, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0)).Value;
        _workflow.AddSystemStatus("Concept", null, StatusCategory.Proposed, StatusWorkflow.NoAlias, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        _active = _workflow.AddSystemStatus("Active", null, StatusCategory.Active, (int)ProductStatusAlias.Active, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        _retired = _workflow.AddSystemStatus("Retired", null, StatusCategory.Done, (int)ProductStatusAlias.Retired, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        _workflow.PublishSystem(EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0)).IsSuccess.Should().BeTrue();

        _statusResolver
            .Setup(r => r.ForScope(ProductWorkflowOwners.Product.Key, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(_workflow));
    }

    private ChangeProductStatusCommandHandler CreateSut() =>
        new(DbContext,
            _statusResolver.Object,
            new TransitionConditionChecker(_evaluators),
            CurrentUser.Object,
            CurrentPrincipal.Object,
            Logger<ChangeProductStatusCommandHandler>(),
            DateTimeProvider.Object);

    [Fact]
    public async Task Handle_ShouldMoveTheProductToTheTargetStatus()
    {
        // Arrange
        var product = SeedProduct(status: StatusRef.From(_active));
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(
            new ChangeProductStatusCommand(product.Id, _retired.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        product.StatusId.Should().Be(_retired.Id);
        product.StatusName.Should().Be("Retired");
        product.StatusAlias.Should().Be(ProductStatusAlias.Retired);
        DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldRecordTheTransition()
    {
        // Arrange
        var product = SeedProduct(status: StatusRef.From(_active));
        var sut = CreateSut();

        // Act
        await sut.Handle(new ChangeProductStatusCommand(product.Id, _retired.Id), TestContext.Current.CancellationToken);

        // Assert
        // The seeded product's opening transition is cleared by the base, so this is the one the command
        // appended — carrying where it came from as well as where it went.
        var transition = product.StatusTransitions.Last();
        transition.FromStatusId.Should().Be(_active.Id);
        transition.ToStatusId.Should().Be(_retired.Id);
    }

    [Fact]
    public async Task Handle_ShouldRaiseTheLifecycleEvent()
    {
        // Arrange
        var product = SeedProduct(status: StatusRef.From(_active));
        var sut = CreateSut();

        // Act
        await sut.Handle(new ChangeProductStatusCommand(product.Id, _retired.Id), TestContext.Current.CancellationToken);

        // Assert
        var raised = product.DomainEvents.OfType<ProductLifecycleChangedEventV2>().Should().ContainSingle().Subject;
        raised.ToAlias.Should().Be(ProductStatusAlias.Retired);
    }

    [Fact]
    public async Task Handle_ShouldRaiseNoEvent_WhenAlreadyInThatStatus()
    {
        // Arrange
        var product = SeedProduct(status: StatusRef.From(_active));
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(
            new ChangeProductStatusCommand(product.Id, _active.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        product.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldRefuseAStatusFromAnotherWorkflow()
    {
        // Arrange
        var other = StatusWorkflow.CreateSystem("Other", null, ProductWorkflowOwners.Product.Key, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0)).Value;
        var foreign = other.AddSystemStatus("Sunset", null, StatusCategory.Active, (int)ProductStatusAlias.Sunset, EventActor.System, Instant.FromUtc(2026, 1, 15, 9, 30, 0));
        var product = SeedProduct(status: StatusRef.From(_active));
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(
            new ChangeProductStatusCommand(product.Id, foreign.Id), TestContext.Current.CancellationToken);

        // Assert
        // Resolving through the assignment is the whole point: a status id alone would have moved the
        // product onto a workflow that does not govern it.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("That status does not belong to 'Product Lifecycle'.");
        product.StatusId.Should().Be(_active.Id);
        DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenNoWorkflowIsAssigned()
    {
        // Arrange
        _statusResolver
            .Setup(r => r.ForScope(ProductWorkflowOwners.Product.Key, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StatusWorkflow>("No workflow is assigned for Product."));

        var product = SeedProduct(status: StatusRef.From(_active));
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(
            new ChangeProductStatusCommand(product.Id, _retired.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("No workflow is assigned for Product.");
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenTheProductDoesNotExist()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var result = await sut.Handle(
            new ChangeProductStatusCommand(Guid.CreateVersion7(), _retired.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product not found.");
    }

    /// <summary>
    /// A published restricted product lifecycle, Concept → Active → Sunset → Retired, served by the resolver
    /// in place of the any-to-any one.
    /// </summary>
    private StatusWorkflow UseRestrictedWorkflow(params TransitionConditionKind[] retireConditions)
    {
        var at = Instant.FromUtc(2026, 1, 15, 9, 30, 0);
        var workflow = StatusWorkflow.Create("Gated Lifecycle", null, ProductWorkflowOwners.Product.Key, EventActor.System, at).Value;
        var concept = workflow.AddStatus("Concept", null, StatusCategory.Proposed, StatusWorkflow.NoAlias, EventActor.System, at).Value;
        var active = workflow.AddStatus("Active", null, StatusCategory.Active, (int)ProductStatusAlias.Active, EventActor.System, at).Value;
        var sunset = workflow.AddStatus("Sunset", null, StatusCategory.Active, (int)ProductStatusAlias.Sunset, EventActor.System, at).Value;
        var retired = workflow.AddStatus("Retired", null, StatusCategory.Done, (int)ProductStatusAlias.Retired, EventActor.System, at).Value;
        workflow.SetTransitionMode(TransitionMode.Restricted, EventActor.System, at);
        workflow.SetTransitions(
            [new(concept.Id, active.Id), new(active.Id, sunset.Id), new(sunset.Id, retired.Id, retireConditions)], EventActor.System, at);
        workflow.Publish(EventActor.System, at).IsSuccess.Should().BeTrue();

        _statusResolver
            .Setup(r => r.ForScope(ProductWorkflowOwners.Product.Key, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(workflow));

        return workflow;
    }

    [Fact]
    public async Task Handle_ShouldMakeAMoveTheRestrictedWorkflowAllows()
    {
        // Arrange
        var workflow = UseRestrictedWorkflow();
        var product = SeedProduct(status: StatusRef.From(workflow.Statuses.Single(s => s.Name == "Concept")));
        var active = workflow.Statuses.Single(s => s.Name == "Active");

        // Act
        var result = await CreateSut().Handle(
            new ChangeProductStatusCommand(product.Id, active.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        product.StatusId.Should().Be(active.Id);
        DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldRefuseAMoveTheRestrictedWorkflowDoesNotAllow()
    {
        // Arrange
        var workflow = UseRestrictedWorkflow();
        var concept = workflow.Statuses.Single(s => s.Name == "Concept");
        var product = SeedProduct(status: StatusRef.From(concept));

        // Act
        var result = await CreateSut().Handle(
            new ChangeProductStatusCommand(product.Id, workflow.Statuses.Single(s => s.Name == "Retired").Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The workflow does not allow a move from 'Concept' to 'Retired'.");
        product.StatusId.Should().Be(concept.Id);
        product.DomainEvents.Should().BeEmpty();
        DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuseAMoveThatNeedsAReason_WithoutOne()
    {
        // Arrange
        var workflow = UseRestrictedWorkflow(TransitionConditionKind.RequiresReason);
        var sunset = workflow.Statuses.Single(s => s.Name == "Sunset");
        var product = SeedProduct(status: StatusRef.From(sunset));

        // Act
        var result = await CreateSut().Handle(
            new ChangeProductStatusCommand(product.Id, workflow.Statuses.Single(s => s.Name == "Retired").Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Moving from 'Sunset' to 'Retired' needs a reason.");
        product.StatusId.Should().Be(sunset.Id);
        product.DomainEvents.Should().BeEmpty();
        DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRecordTheReason_OnAMoveThatNeedsOne()
    {
        // Arrange
        var workflow = UseRestrictedWorkflow(TransitionConditionKind.RequiresReason);
        var product = SeedProduct(status: StatusRef.From(workflow.Statuses.Single(s => s.Name == "Sunset")));
        var retired = workflow.Statuses.Single(s => s.Name == "Retired");

        // Act
        var result = await CreateSut().Handle(
            new ChangeProductStatusCommand(product.Id, retired.Id, "No longer sold."), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        product.StatusId.Should().Be(retired.Id);
        product.StatusTransitions.Last().Reason.Should().Be("No longer sold.");
        DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ShouldHandTheProductWhatAnEvaluatorDecided(bool approved)
    {
        // Arrange
        var workflow = UseRestrictedWorkflow(TransitionConditionKind.RequiresPassedApproval);
        var sunset = workflow.Statuses.Single(s => s.Name == "Sunset");
        var product = SeedProduct(status: StatusRef.From(sunset));
        var retired = workflow.Statuses.Single(s => s.Name == "Retired");

        var evaluator = new Mock<ITransitionConditionEvaluator>();
        evaluator.SetupGet(e => e.Kind).Returns(TransitionConditionKind.RequiresPassedApproval);
        evaluator
            .Setup(e => e.IsMet(
                It.Is<TransitionConditionMove>(m => m.RecordId == product.Id && m.FromStatusId == sunset.Id && m.OwnerType == ProductWorkflowOwners.Product.Key),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(approved);
        _evaluators.Add(evaluator.Object);

        // Act
        var result = await CreateSut().Handle(
            new ChangeProductStatusCommand(product.Id, retired.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().Be(approved, result.IsFailure ? result.Error : null);
        product.StatusId.Should().Be(approved ? retired.Id : sunset.Id);
        DbContext.SaveChangesCallCount.Should().Be(approved ? 1 : 0);
        if (!approved)
        {
            result.Error.Should().Be("Moving from 'Sunset' to 'Retired' needs a passed approval.");
        }
    }
}
