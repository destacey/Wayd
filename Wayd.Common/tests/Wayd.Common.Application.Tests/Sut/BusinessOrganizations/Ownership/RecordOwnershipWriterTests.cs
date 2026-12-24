using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Ownership;

public sealed class RecordOwnershipWriterTests
{
    private static readonly LocalDate _july = new(2026, 7, 1);

    private readonly OwnershipTestHarness _harness = new();
    private readonly RecordOwnershipWriter _sut;

    public RecordOwnershipWriterTests() => _sut = new(_harness.Organizations.DbContext, _harness.Organizations.DateTimeProvider);

    [Fact]
    public async Task BeginRemoval_RemovesOnlyTheRecordsOwnerships_AndLeavesTheSaveAndCommitToTheCaller()
    {
        // Arrange
        Guid[] crews = [Guid.NewGuid(), Guid.NewGuid()];
        var removed = crews.Select(c => _harness.SetOwner(c, _harness.Organizations.Emea, _july)).ToList();
        var kept = _harness.SetOwner(Guid.NewGuid(), _harness.Organizations.Emea, _july);

        // Act
        await using var unitOfWork = await _sut.BeginRemoval(OwnershipTestHarness.Crew.Key, crews, EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        _harness.Organizations.DbContext.RecordOwnerships.Should().ContainSingle().Which.Should().BeSameAs(kept);
        removed.SelectMany(o => o.DomainEvents).Should().AllBeOfType<RecordOwnershipRemovedEvent>()
            .Which.Select(e => e.SubjectId).Should().Equal(crews);
        _harness.Organizations.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.Organizations.DbContext.CommitCallCount.Should().Be(0);
    }

    [Fact]
    public async Task BeginRemoval_Throws_ForAnUnknownKind()
    {
        // Act
        var unknown = () => _sut.BeginRemoval("test.ownership.unknown", [Guid.NewGuid()], EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        await unknown.Should().ThrowAsync<ArgumentException>();
    }
}
