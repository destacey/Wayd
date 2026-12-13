using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.Integrations.AzureDevOps.Models.Projects;
using Wayd.Integrations.AzureDevOps.Models.WorkItems;
using Wayd.Integrations.AzureDevOps.Utils;
using Wayd.Integrations.AzureDevOps.Tests.Support;

namespace Wayd.Integrations.AzureDevOps.Tests.Sut.Models.WorkItems;

public class WorkItemResponseTests
{
    [Fact]
    public void ToIExternalWorkItems_WithKnownIteration_MapsTeamAndIterationFields()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var identifier = Guid.NewGuid();
        var iteration = MakeIteration(id: 5, identifier, teamId);
        var workItem = MakeWorkItem(id: 101, iterationId: 5);

        // Act
        var result = new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([iteration], NullLogger.Instance);

        // Assert
        var mapped = result.Should().ContainSingle().Subject;
        mapped.IterationId.Should().Be(5);
        mapped.TeamId.Should().Be(teamId);
        mapped.ExternalTeamIdentifier.Should().Be(identifier.ToString());
    }

    [Fact]
    public void ToIExternalWorkItems_WithIterationIdNotInSyncedSet_SyncsItemWithNullIterationAndTeam()
    {
        // Arrange - System.IterationId defaults to 0 when Azure DevOps has no iteration assigned;
        // it can also reference an iteration outside the cached tree. Either way the item must
        // still sync rather than throw KeyNotFoundException.
        var workItem = MakeWorkItem(id: 102, iterationId: 0);

        // Act
        var act = () => new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], NullLogger.Instance);

        // Assert
        var result = act.Should().NotThrow().Subject;
        var mapped = result.Should().ContainSingle().Subject;
        mapped.IterationId.Should().BeNull();
        mapped.TeamId.Should().BeNull();
        mapped.ExternalTeamIdentifier.Should().BeNull();
    }

    [Fact]
    public void ToIExternalWorkItems_WithNoIterationAssigned_DoesNotLogWarning()
    {
        // Arrange - IterationId == 0 is the routine "no iteration assigned" case (common for
        // backlog items) and would flood the logs at Warning level on a large sync if it logged
        // per occurrence; it must stay silent.
        var workItem = MakeWorkItem(id: 103, iterationId: 0);
        var logger = new FakeLogger();

        // Act
        new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], logger);

        // Assert
        logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public void ToIExternalWorkItems_WithNonZeroIterationIdMissingFromSyncedSet_LogsWarning()
    {
        // Arrange - a non-zero iteration id genuinely referenced by the work item but absent from
        // the synced set (e.g. added after the iteration cache snapshot) is a real gap worth a
        // warning, unlike the routine "no iteration assigned" (IterationId == 0) case.
        var workItem = MakeWorkItem(id: 104, iterationId: 999);
        var logger = new FakeLogger();

        // Act
        new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], logger);

        // Assert
        logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning && e.Message.Contains("104") && e.Message.Contains("999"));
    }

    [Fact]
    public void ToIExternalWorkItems_WithMixOfKnownAndUnknownIterations_MapsEachIndependently()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var identifier = Guid.NewGuid();
        var iteration = MakeIteration(id: 5, identifier, teamId);
        var knownItem = MakeWorkItem(id: 201, iterationId: 5);
        var unknownItem = MakeWorkItem(id: 202, iterationId: 999);

        // Act
        var result = new List<WorkItemResponse> { knownItem, unknownItem }.ToIExternalWorkItems([iteration], NullLogger.Instance);

        // Assert
        result.Should().HaveCount(2);
        result.Single(w => w.Id == 201).TeamId.Should().Be(teamId);
        result.Single(w => w.Id == 202).TeamId.Should().BeNull();
    }

    [Fact]
    public void ToIExternalWorkItems_WithAllThreeEstimates_KeepsEachSeparately()
    {
        // Arrange - one item can hold values in several estimate fields at once
        var workItem = MakeWorkItem(id: 301, iterationId: 0);
        workItem.Fields.StoryPoints = 3;
        workItem.Fields.Effort = 8;
        workItem.Fields.Size = 5;

        // Act
        var result = new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], NullLogger.Instance);

        // Assert
        var mapped = result.Should().ContainSingle().Subject;
        mapped.StoryPoints.Should().Be(3);
        mapped.Effort.Should().Be(8);
        mapped.Size.Should().Be(5);
    }

    [Fact]
    public void ToIExternalWorkItems_WithOneEstimate_LeavesTheOthersEmpty()
    {
        // Arrange - a Scrum item carries Effort only
        var workItem = MakeWorkItem(id: 302, iterationId: 0);
        workItem.Fields.Effort = 13;

        // Act
        var result = new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], NullLogger.Instance);

        // Assert
        var mapped = result.Should().ContainSingle().Subject;
        mapped.StoryPoints.Should().BeNull();
        mapped.Effort.Should().Be(13);
        mapped.Size.Should().BeNull();
    }

    [Fact]
    public void ToIExternalWorkItems_WithNegativeEstimates_ClampsEachToZero()
    {
        // Arrange
        var workItem = MakeWorkItem(id: 303, iterationId: 0);
        workItem.Fields.StoryPoints = -1;
        workItem.Fields.Effort = -2;
        workItem.Fields.Size = -3;

        // Act
        var result = new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], NullLogger.Instance);

        // Assert
        var mapped = result.Should().ContainSingle().Subject;
        mapped.StoryPoints.Should().Be(0);
        mapped.Effort.Should().Be(0);
        mapped.Size.Should().Be(0);
    }

    [Fact]
    public void ToIExternalWorkItems_WithRichText_ConvertsEachFieldByItsOwnFormat()
    {
        // Arrange - an organization can switch some fields to Markdown and leave others in HTML
        var workItem = MakeWorkItem(id: 401, iterationId: 0);
        // Markdown can hold raw HTML too; only the reported format keeps it from being converted
        workItem.Fields.Description = "Already *Markdown* with <u>raw</u> HTML";
        workItem.Fields.AcceptanceCriteria = "<div>Must <b>pass</b></div>";
        workItem.Fields.ReproSteps = "<ol><li>Open</li><li>Crash</li></ol>";
        workItem.MultilineFieldsFormat = new()
        {
            ["System.Description"] = "markdown",
            ["Microsoft.VSTS.Common.AcceptanceCriteria"] = "html",
            ["Microsoft.VSTS.TCM.ReproSteps"] = "html",
        };

        // Act
        var result = new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], NullLogger.Instance);

        // Assert
        var mapped = result.Should().ContainSingle().Subject;
        mapped.Description.Should().Be("Already *Markdown* with <u>raw</u> HTML");
        mapped.AcceptanceCriteria.Should().Be("Must **pass**");
        mapped.ReproSteps.Should().Be("1. Open\n2. Crash");
    }

    [Fact]
    public void ToIExternalWorkItems_WithRichTextAlreadyConverted_DoesNotConvertItAgain()
    {
        // Arrange - the work item client converts each batch as it arrives; converting the Markdown again as
        // HTML would escape its escapes
        var workItem = MakeWorkItem(id: 403, iterationId: 0);
        workItem.Fields.Description = "<div>[x] done</div>";
        workItem.MultilineFieldsFormat = new() { ["System.Description"] = "html" };
        workItem.ConvertRichTextToMarkdown();

        // Act
        var result = new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], NullLogger.Instance);

        // Assert
        result.Should().ContainSingle().Which.Description.Should().Be(@"\[x] done");
    }

    [Fact]
    public void ToIExternalWorkItems_WithoutRichText_LeavesTheFieldsEmpty()
    {
        // Arrange
        var workItem = MakeWorkItem(id: 402, iterationId: 0);

        // Act
        var result = new List<WorkItemResponse> { workItem }.ToIExternalWorkItems([], NullLogger.Instance);

        // Assert
        var mapped = result.Should().ContainSingle().Subject;
        mapped.Description.Should().BeNull();
        mapped.AcceptanceCriteria.Should().BeNull();
        mapped.ReproSteps.Should().BeNull();
    }

    [Fact]
    public void WorkItemResponse_DeserializesTheFieldFormats()
    {
        // Arrange
        const string json = """
            {"id":7,"fields":{"System.Title":"T","System.WorkItemType":"Bug","System.State":"New",
              "System.CreatedBy":{"uniqueName":"a@b.example"},"System.ChangedBy":{"uniqueName":"a@b.example"},
              "System.Description":"Hi"},
             "multilineFieldsFormat":{"System.Description":"markdown"}}
            """;

        // Act
        var response = System.Text.Json.JsonSerializer.Deserialize<WorkItemResponse>(json)!;

        // Assert
        response.Fields.Description.Should().Be("Hi");
        response.FormatOf("System.Description").Should().Be(RichTextFormat.Markdown);
    }

    [Fact]
    public void FormatOf_WithNoFormatsReported_IsUnknown()
    {
        // Arrange
        var workItem = MakeWorkItem(id: 501, iterationId: 0);

        // Act
        var format = workItem.FormatOf("System.Description");

        // Assert
        format.Should().Be(RichTextFormat.Unknown);
    }

    [Fact]
    public void FormatOf_WithAnEmptyFormatMap_IsUnknown()
    {
        // Arrange - what workitemsbatch returns when the request names its fields, whatever the format
        var workItem = MakeWorkItem(id: 503, iterationId: 0);
        workItem.MultilineFieldsFormat = [];

        // Act
        var format = workItem.FormatOf("System.Description");

        // Assert
        format.Should().Be(RichTextFormat.Unknown);
    }

    [Fact]
    public void FormatOf_WithAFieldLeftOutOfTheReportedFormats_IsHtml()
    {
        // Arrange - once formats are reported, a field without one has never been switched to Markdown
        var workItem = MakeWorkItem(id: 502, iterationId: 0);
        workItem.MultilineFieldsFormat = new() { ["Microsoft.VSTS.TCM.ReproSteps"] = "markdown" };

        // Act
        var format = workItem.FormatOf("System.Description");

        // Assert
        format.Should().Be(RichTextFormat.Html);
    }

    [Theory]
    [InlineData("System.Description", "markdown", RichTextFormat.Markdown)]
    [InlineData("system.description", "Markdown", RichTextFormat.Markdown)]
    [InlineData("System.Description", "html", RichTextFormat.Html)]
    [InlineData("System.Description", "somethingNew", RichTextFormat.Html)]
    public void FormatOf_WithTheFieldsFormatReported_ReadsIt(string key, string value, RichTextFormat expected)
    {
        // Arrange
        var workItem = MakeWorkItem(id: 503, iterationId: 0);
        workItem.MultilineFieldsFormat = new() { [key] = value };

        // Act
        var format = workItem.FormatOf("System.Description");

        // Assert
        format.Should().Be(expected);
    }

    private static WorkItemResponse MakeWorkItem(int id, int iterationId)
    {
        return new WorkItemResponse
        {
            Id = id,
            Fields = new WorkItemFieldsResponse
            {
                Title = "Sample work item",
                WorkItemType = "User Story",
                State = "Active",
                CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                CreatedBy = new() { UniqueName = "dev@acme.example" },
                ChangedDate = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
                ChangedBy = new() { UniqueName = "dev@acme.example" },
                IterationId = iterationId
            }
        };
    }

    private static IterationDto MakeIteration(int id, Guid identifier, Guid teamId)
    {
        return new IterationDto
        {
            Id = id,
            Identifier = identifier,
            Name = "Sprint 1",
            Path = "\\Atlas\\Sprint 1",
            TeamId = teamId
        };
    }
}
