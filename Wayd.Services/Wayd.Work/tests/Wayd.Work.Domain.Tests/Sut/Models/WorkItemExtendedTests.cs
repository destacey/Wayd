using Wayd.Work.Domain.Models;

namespace Wayd.Work.Domain.Tests.Sut.Models;

public sealed class WorkItemExtendedTests
{
    private const string IterationPath = "Contoso\\Sprint 14";
    private const string AssignedTo = "6f2a0c94-e5b8-4d17-9a63-2c8e1b74f052";
    private const string CreatedBy = "8d1e5c70-3a84-4b29-9f61-2c7e0a53d918";

    private static readonly Guid _workItemId = Guid.Parse("1c9f0a3e-6b4d-4f2a-9c81-5d0e7a2b4f63");

    [Fact]
    public void Create_ReturnsNull_WhenNothingWasReported()
    {
        // Arrange & Act
        var extended = WorkItemExtended.Create(_workItemId, null);

        // Assert
        extended.Should().BeNull();
    }

    [Fact]
    public void Create_ReturnsARow_WhenOnlyTheTeamIdentifierIsPresent()
    {
        // Arrange & Act
        var extended = WorkItemExtended.Create(_workItemId, IterationPath);

        // Assert
        extended.Should().NotBeNull();
        extended!.ExternalTeamIdentifier.Should().Be(IterationPath);
    }

    // Keying the row on the iteration path alone would drop the identity ids of any item without one,
    // and WorkItem.Update clears ExtendedProps when handed null, so those ids would vanish on the next sync.
    [Fact]
    public void Create_ReturnsARow_WhenOnlyAnExternalIdentityIsPresent()
    {
        // Arrange & Act
        var extended = WorkItemExtended.Create(_workItemId, null, assignedToExternalId: AssignedTo);

        // Assert
        extended.Should().NotBeNull();
        extended!.AssignedToExternalId.Should().Be(AssignedTo);
        extended.ExternalTeamIdentifier.Should().BeNull();
    }

    [Fact]
    public void Create_KeepsEveryReportedIdentity()
    {
        // Arrange & Act
        var extended = WorkItemExtended.Create(
            _workItemId,
            IterationPath,
            assignedToExternalId: AssignedTo,
            createdByExternalId: CreatedBy,
            lastModifiedByExternalId: CreatedBy);

        // Assert
        extended.Should().NotBeNull();
        extended!.AssignedToExternalId.Should().Be(AssignedTo);
        extended.CreatedByExternalId.Should().Be(CreatedBy);
        extended.LastModifiedByExternalId.Should().Be(CreatedBy);
    }

    // The rich text is often all an item reports beyond its team, so each field alone must keep the row.
    [Theory]
    [InlineData("Description", null, null)]
    [InlineData(null, "Criteria", null)]
    [InlineData(null, null, "Steps")]
    public void Create_ReturnsARow_WhenOnlyRichTextIsPresent(string? description, string? acceptanceCriteria, string? reproSteps)
    {
        // Arrange & Act
        var extended = WorkItemExtended.Create(
            _workItemId,
            null,
            description: description,
            acceptanceCriteria: acceptanceCriteria,
            reproSteps: reproSteps);

        // Assert
        extended.Should().NotBeNull();
        extended!.Description.Should().Be(description);
        extended.AcceptanceCriteria.Should().Be(acceptanceCriteria);
        extended.ReproSteps.Should().Be(reproSteps);
    }

    [Fact]
    public void Update_CarriesEveryFieldFromTheIncomingRow()
    {
        // Arrange
        var extended = WorkItemExtended.Create(_workItemId, IterationPath)!;
        var incoming = WorkItemExtended.Create(
            _workItemId,
            "Contoso\\Sprint 15",
            assignedToExternalId: AssignedTo,
            createdByExternalId: CreatedBy,
            lastModifiedByExternalId: CreatedBy,
            description: "New description",
            acceptanceCriteria: "New criteria",
            reproSteps: "New steps");

        // Act
        extended.Update(incoming);

        // Assert
        extended.ExternalTeamIdentifier.Should().Be("Contoso\\Sprint 15");
        extended.AssignedToExternalId.Should().Be(AssignedTo);
        extended.CreatedByExternalId.Should().Be(CreatedBy);
        extended.LastModifiedByExternalId.Should().Be(CreatedBy);
        extended.Description.Should().Be("New description");
        extended.AcceptanceCriteria.Should().Be("New criteria");
        extended.ReproSteps.Should().Be("New steps");
    }

    [Fact]
    public void Update_ClearsEveryField_WhenTheSourceReportsNothing()
    {
        // Arrange
        var extended = WorkItemExtended.Create(
            _workItemId,
            IterationPath,
            assignedToExternalId: AssignedTo,
            description: "Description",
            acceptanceCriteria: "Criteria",
            reproSteps: "Steps")!;

        // Act
        extended.Update(null);

        // Assert
        extended.ExternalTeamIdentifier.Should().BeNull();
        extended.AssignedToExternalId.Should().BeNull();
        extended.Description.Should().BeNull();
        extended.AcceptanceCriteria.Should().BeNull();
        extended.ReproSteps.Should().BeNull();
    }
}
