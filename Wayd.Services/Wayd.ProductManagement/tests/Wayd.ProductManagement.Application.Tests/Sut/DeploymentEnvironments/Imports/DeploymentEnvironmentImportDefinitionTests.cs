using CSharpFunctionalExtensions;
using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ProductManagement;
using Wayd.Common.Domain.Imports;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.ProductManagement.Application.DeploymentEnvironments.Dtos;
using Wayd.ProductManagement.Application.DeploymentEnvironments.Imports;
using Wayd.ProductManagement.Application.Tests.Infrastructure;
using Wayd.ProductManagement.Domain.Models;

namespace Wayd.ProductManagement.Application.Tests.Sut.DeploymentEnvironments.Imports;

/// <summary>
/// Importing deployment environments. The definition's own work is refusing a name that is already taken
/// and retiring the rows a backfill marks inactive.
/// </summary>
public sealed class DeploymentEnvironmentImportDefinitionTests
{
    private const int CreatePass = 0;

    private static readonly Instant Now = Instant.FromUtc(2026, 4, 1, 9, 0, 0);

    private readonly FakeProductManagementDbContext _dbContext = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Mock<IDateTimeProvider> _dateTimeProvider = new();

    private readonly string _userId = Guid.CreateVersion7().ToString();
    private readonly Mock<IFeatureFlags> _featureFlags = new();
    private readonly DeploymentEnvironmentImportDefinition _definition;

    public DeploymentEnvironmentImportDefinitionTests()
    {
        _currentUser.Setup(u => u.GetUserId()).Returns(_userId);
        _dateTimeProvider.SetupGet(d => d.Now).Returns(Now);

        _definition = new DeploymentEnvironmentImportDefinition(
            _dbContext,
            _currentUser.Object,
            _dateTimeProvider.Object,
            _featureFlags.Object,
            new ImportPayloadSerializer());
    }

    private ImportProcessRow[] Rows(params ImportDeploymentEnvironmentDto[] environments) =>
        [.. environments.Select((e, i) => ImportProcessRow.Create($"r{i + 1}", i + 1, _definition.SerializeRow(e)))];

    private Task<Result<ImportPassResult>> Run(params ImportDeploymentEnvironmentDto[] environments) =>
        _definition.ExecutePass(
            Guid.CreateVersion7(), CreatePass, Rows(environments), isFinalChunk: true, TestContext.Current.CancellationToken);

    private static ImportDeploymentEnvironmentDto Row(
        string name = "Production",
        EnvironmentCategory category = EnvironmentCategory.Production,
        int ringOrder = 0,
        bool isActive = true) =>
        new(name, category, ringOrder, isActive);

    [Fact]
    public void Definition_AppliesEnvironmentByEnvironment()
    {
        // Arrange & Act & Assert
        _definition.Atomicity.Should().Be(ImportAtomicity.PerGroup);
        _definition.GroupNoun.Should().Be("environment");
        _definition.Passes.Single().Name.Should().Be("CreateEnvironments");
        _definition.Passes.Single().Scope.Should().Be(ImportPassScope.Chunked);
    }

    [Fact]
    public void GroupKeysOf_IsTheTrimmedName()
    {
        // Act
        var key = _definition.GroupKeysOf([("r1", _definition.SerializeRow(Row(" Production ")))]).Single();

        // Assert
        key.Should().Be("Production");
    }

    [Fact]
    public async Task CreateEnvironments_CreatesEveryRowInTheFile()
    {
        // Arrange & Act
        var result = await Run(
            Row("Development", EnvironmentCategory.Development, 0),
            Row("Staging", EnvironmentCategory.Staging, 1),
            Row("Production", EnvironmentCategory.Production, 2));

        // Assert
        result.Value.Rows.Should().NotBeEmpty().And.AllSatisfy(r => r.Failed.Should().BeFalse());
        _dbContext.DeploymentEnvironments.Should().HaveCount(3);
    }

    [Fact]
    public async Task CreateEnvironments_RecordsWhatEachRowSaid()
    {
        // Arrange & Act
        var result = await Run(Row("prod-eu", EnvironmentCategory.Production, 3));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeFalse();

        var environment = _dbContext.DeploymentEnvironments.Single();
        environment.Name.Should().Be("prod-eu");
        environment.Category.Should().Be(EnvironmentCategory.Production);
        environment.RingOrder.Should().Be(3);
        environment.IsActive.Should().BeTrue();
        outcome.CreatedEntityId.Should().Be(environment.Id);
    }

    [Fact]
    public async Task CreateEnvironments_RetiresARowMarkedInactive()
    {
        // Arrange — through the real transition, so the retirement is recorded the way one made by hand
        // would be
        // Act
        var result = await Run(Row("QA2", EnvironmentCategory.Testing, isActive: false));

        // Assert
        result.Value.Rows.Single().Failed.Should().BeFalse();

        var environment = _dbContext.DeploymentEnvironments.Single();
        environment.IsActive.Should().BeFalse();

        // Both creation and retirement are deferred until persistence so Key is assigned
        environment.ExecutePostPersistenceActions();

        var events = environment.DomainEvents.ToList();
        events.Should().HaveCount(2);
        events[0].Should().BeOfType<EnvironmentAddedEvent>();
        var retired = events[1].Should().BeOfType<EnvironmentRetiredEventV2>().Subject;
        retired.Actor.Kind.Should().Be(EventActorKind.Import);
        retired.Actor.UserId.Should().Be(_userId);
    }

    [Fact]
    public async Task CreateEnvironments_RejectsARowWhoseNameAlreadyExists()
    {
        // Arrange — names are what the deployments import resolves against, so a second environment with
        // the same name would make that resolution ambiguous
        _dbContext.AddDeploymentEnvironment(DeploymentEnvironment.Create(
            "Production", EnvironmentCategory.Production, 0, EventActor.System, Now));

        // Act
        var result = await Run(Row("Production"));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeTrue();
        outcome.Error.Should().Contain("Production");
        _dbContext.DeploymentEnvironments.Should().ContainSingle();
    }

    [Fact]
    public async Task CreateEnvironments_TrimsANameSurroundedByWhitespace()
    {
        // Arrange & Act
        var result = await Run(Row(" Staging ", EnvironmentCategory.Staging));

        // Assert
        result.Value.Rows.Single().Failed.Should().BeFalse();
        _dbContext.DeploymentEnvironments.Single().Name.Should().Be("Staging");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsEnabled_FollowsTheProductManagementModule(bool moduleIsOn)
    {
        // Arrange
        _featureFlags
            .Setup(f => f.IsEnabled(Modules.Names.ProductManagement, It.IsAny<CancellationToken>()))
            .ReturnsAsync(moduleIsOn);

        // Act
        var enabled = await _definition.IsEnabled(TestContext.Current.CancellationToken);

        // Assert
        enabled.Should().Be(moduleIsOn);
    }
}
