using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.AppIntegration;
using NodaTime;

namespace Wayd.Common.Domain.Tests.Sut.AppIntegrations;

public sealed class ExternalIdentityMappingKeyingTests
{
    private const string IdentityGuid = "6f2a0c94-e5b8-4d17-9a63-2c8e1b74f052";
    private const string OtherIdentityGuid = "9e3b7d15-0c4a-4b82-a6f1-58d2e0c37a49";
    private const string SystemId = "0b6e2f4a-91c3-4d58-a7e0-3f8c1d2b5a96";

    private static readonly Guid _firstConnectionId = Guid.Parse("1c9f0a3e-6b4d-4f2a-9c81-5d0e7a2b4f63");
    private static readonly Guid _secondConnectionId = Guid.Parse("5a2d8e6b-3f71-4c09-b4e2-9d1c6a0f7e35");
    private static readonly Guid _employeeId = Guid.Parse("3d9a5f71-84c2-4e60-b1d7-6f2a0c94e5b8");
    private static readonly Guid _otherEmployeeId = Guid.Parse("7b1e4c28-9f03-4a56-8d72-0e5a3c96b1d4");
    private static readonly Instant _seen = Instant.FromUtc(2026, 8, 20, 12, 0, 0);
    private static readonly Instant _later = Instant.FromUtc(2026, 8, 21, 12, 0, 0);
    private static readonly Instant _now = Instant.FromUtc(2026, 11, 28, 12, 0, 0);

    private static ExternalIdentityMapping Unkeyed(Guid connectionId, string externalId = IdentityGuid, Instant? seen = null)
    {
        var mapping = ExternalIdentityMapping.CreateUnmapped(
            new ExternalIdentityScope(Connector.AzureDevOps, null, connectionId), externalId, null, "Avery Chen", null, EventActor.System, seen ?? _seen);
        mapping.ClearDomainEvents();
        return mapping;
    }

    private static ExternalIdentityMapping MappedTo(Guid connectionId, Guid employeeId, Instant seen)
    {
        var mapping = Unkeyed(connectionId, IdentityGuid, seen);
        mapping.MapToEmployee(employeeId, EventActor.System, seen);
        mapping.ClearDomainEvents();
        return mapping;
    }

    [Fact]
    public void Merge_DistinctPeople_MergesNothing()
    {
        // Arrange
        var first = Unkeyed(_firstConnectionId);
        var second = Unkeyed(_secondConnectionId, OtherIdentityGuid);

        // Act
        var result = ExternalIdentityMappingKeying.Merge([first, second], EventActor.System, _now);

        // Assert
        result.Kept.Should().BeEquivalentTo([first, second]);
        result.Merged.Should().BeEmpty();
        result.Kept.Should().NotBeEmpty().And.OnlyContain(m => m.DomainEvents.Count == 0);
    }

    [Fact]
    public void Merge_SamePersonFromTwoConnections_KeepsTheAdminDecision_AndKeysNothing()
    {
        // Arrange
        var decided = MappedTo(_firstConnectionId, _employeeId, _seen);
        var recent = Unkeyed(_secondConnectionId, IdentityGuid.ToUpperInvariant(), _later);

        // Act
        var result = ExternalIdentityMappingKeying.Merge([recent, decided], EventActor.System, _now);

        // Assert
        result.Kept.Should().ContainSingle().Which.Should().BeSameAs(decided);
        decided.SystemId.Should().BeNull();
        decided.EmployeeId.Should().Be(_employeeId);
        result.Merged.Should().ContainSingle().Which.Should().BeSameAs(recent);
        var merged = recent.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ExternalIdentityMappingMergedEvent>().Subject;
        merged.MergedIntoId.Should().Be(decided.Id);
        merged.Status.Should().Be(ExternalIdentityMappingStatus.Unmapped);
        merged.KeptStatus.Should().Be(ExternalIdentityMappingStatus.ManuallyMapped);
        merged.KeptEmployeeId.Should().Be(_employeeId);
    }

    [Fact]
    public void Merge_TwoConflictingDecisions_KeepsTheMostRecentlySeen_AndRecordsTheOneDropped()
    {
        // Arrange
        var older = MappedTo(_firstConnectionId, _employeeId, _seen);
        var recent = MappedTo(_secondConnectionId, _otherEmployeeId, _later);

        // Act
        var result = ExternalIdentityMappingKeying.Merge([older, recent], EventActor.System, _now);

        // Assert
        result.Kept.Should().ContainSingle().Which.Should().BeSameAs(recent);
        var merged = older.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ExternalIdentityMappingMergedEvent>().Subject;
        merged.Status.Should().Be(ExternalIdentityMappingStatus.ManuallyMapped);
        merged.EmployeeId.Should().Be(_employeeId);
        merged.KeptStatus.Should().Be(ExternalIdentityMappingStatus.ManuallyMapped);
        merged.KeptEmployeeId.Should().Be(_otherEmployeeId);
    }

    [Fact]
    public void AssignSystem_KeysOnlyTheUnkeyed_AndReturnsThem()
    {
        // Arrange
        var unkeyed = Unkeyed(_firstConnectionId);
        var keyed = ExternalIdentityMapping.CreateUnmapped(
            new ExternalIdentityScope(Connector.AzureDevOps, SystemId, _secondConnectionId), OtherIdentityGuid, null, "Jordan Lee", null, EventActor.System, _seen);
        keyed.ClearDomainEvents();

        // Act
        var assigned = ExternalIdentityMappingKeying.AssignSystem([unkeyed, keyed], SystemId, EventActor.System, _now);

        // Assert
        assigned.Should().ContainSingle().Which.Should().BeSameAs(unkeyed);
        unkeyed.SystemId.Should().Be(SystemId);
        unkeyed.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ExternalIdentityMappingSystemAssignedEvent>();
        keyed.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void AssignSystem_WithoutASystem_KeysNothing()
    {
        // Arrange
        var unkeyed = Unkeyed(_firstConnectionId);

        // Act
        var assigned = ExternalIdentityMappingKeying.AssignSystem([unkeyed], null, EventActor.System, _now);

        // Assert
        assigned.Should().BeEmpty();
        unkeyed.SystemId.Should().BeNull();
        unkeyed.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Kept_PicksOnePerPerson_WithoutRaisingAnything()
    {
        // Arrange
        var decided = MappedTo(_firstConnectionId, _employeeId, _seen);
        var recent = Unkeyed(_secondConnectionId, IdentityGuid, _later);
        var other = Unkeyed(_secondConnectionId, OtherIdentityGuid);

        // Act
        var kept = ExternalIdentityMappingKeying.Kept([recent, decided, other]);

        // Assert
        kept.Should().BeEquivalentTo([decided, other]);
        new[] { decided, recent, other }.Should().NotBeEmpty().And.OnlyContain(m => m.DomainEvents.Count == 0);
    }
}
