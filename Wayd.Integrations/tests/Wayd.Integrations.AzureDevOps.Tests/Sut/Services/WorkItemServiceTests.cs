using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.Integrations.AzureDevOps.Models.WorkItems;
using Wayd.Integrations.AzureDevOps.Services;
using Wayd.Integrations.AzureDevOps.Tests.Support;

namespace Wayd.Integrations.AzureDevOps.Tests.Sut.Services;

public class WorkItemServiceTests
{
    private const string OrganizationUrl = "https://dev.azure.com/acme";
    private const string Token = "test-pat-token";
    private const string ApiVersion = "7.0";
    private const string ProjectName = "Atlas";

    private static readonly DateTime _lastChangedDate = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly DateTimeOffset _now = new(2026, 12, 11, 15, 0, 0, TimeSpan.Zero);

    private readonly StubHttpMessageHandler _handler = new();
    private readonly RecordingTimeProvider _timeProvider = new(_now);
    private readonly WorkItemService _sut;

    public WorkItemServiceTests()
    {
        _sut = new WorkItemService(new HttpClient(_handler), OrganizationUrl, Token, ApiVersion, _timeProvider, NullLogger<WorkItemService>.Instance);
    }

    [Fact]
    public async Task GetDeletedWorkItemIds_CombinesRecycleBinAndTypeChangedIdsDistinct()
    {
        // Arrange - id 11 appears in both the recycle bin and the type-changed query
        _handler.EnqueueResponse(HttpStatusCode.OK, RecycleBinJson(10, 11));
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(11, 12));

        // Act
        var result = await _sut.GetDeletedWorkItemIds(ProjectName, _lastChangedDate, ["Epic", "Feature"], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().BeEquivalentTo(new[] { 10, 11, 12 });
    }

    [Fact]
    public async Task GetDeletedWorkItemIds_QueriesTypeChangesWithNotInOverSyncedTypes()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, RecycleBinJson());
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson());

        // Act
        await _sut.GetDeletedWorkItemIds(ProjectName, _lastChangedDate, ["Epic", "Feature"], TestContext.Current.CancellationToken);

        // Assert
        _handler.Requests.Should().HaveCount(2);
        var wiqlQuery = GetWiqlQuery(_handler.Requests[1].Body!);
        wiqlQuery.Should().Contain("[System.WorkItemType] NOT IN ('Epic','Feature')");
    }

    [Fact]
    public async Task GetDeletedWorkItemIds_WithNoSyncedTypes_OnlyQueriesRecycleBin()
    {
        // Arrange - with no type filter every type is synced, so no type-changed query applies
        _handler.EnqueueResponse(HttpStatusCode.OK, RecycleBinJson(10));

        // Act
        var result = await _sut.GetDeletedWorkItemIds(ProjectName, _lastChangedDate, [], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().BeEquivalentTo(new[] { 10 });
        _handler.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task GetDeletedWorkItemIds_WithNoTypeChangeWindow_OnlyQueriesRecycleBin()
    {
        // Arrange - a full sync has no window, so it skips the type-changed query
        _handler.EnqueueResponse(HttpStatusCode.OK, RecycleBinJson(10));

        // Act
        var result = await _sut.GetDeletedWorkItemIds(ProjectName, null, ["Epic", "Feature"], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().BeEquivalentTo(new[] { 10 });
        _handler.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task GetWorkItems_WhenUnderlyingCallIsCancelled_PropagatesCancellationInsteadOfReturningFailure()
    {
        // Arrange - a genuine cancellation (caller's token fired) must not be laundered into an
        // ordinary Result.Failure; the caller's own cancellation handling depends on the exception
        // actually reaching it.
        _handler.ThrowOperationCanceledOnNextSend = true;

        // Act
        var act = () => _sut.GetWorkItems(ProjectName, _lastChangedDate, [], TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task GetDeletedWorkItemIds_WhenRecycleBinFails_ReturnsFailureWithStatusDetail()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.Unauthorized, """{"message":"access denied"}""");

        // Act
        var result = await _sut.GetDeletedWorkItemIds(ProjectName, _lastChangedDate, ["Epic"], TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("401");
    }

    [Fact]
    public async Task GetWorkItems_RequestsAllThreeEstimateFields()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(101));
        _handler.EnqueueResponse(HttpStatusCode.OK, """{"count":0,"value":[]}""");

        // Act
        await ReadAll(_sut);

        // Assert
        using var document = JsonDocument.Parse(_handler.Requests[1].Body!);
        var fields = document.RootElement.GetProperty("fields").EnumerateArray().Select(f => f.GetString()).ToList();
        fields.Should().Contain([
            "Microsoft.VSTS.Scheduling.StoryPoints",
            "Microsoft.VSTS.Scheduling.Effort",
            "Microsoft.VSTS.Scheduling.Size"]);
    }

    [Fact]
    public async Task GetWorkItems_RequestsTheRichTextFields()
    {
        // Arrange - done in the item read itself, so each value arrives with the format that says how to read it
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(101));
        _handler.EnqueueResponse(HttpStatusCode.OK, """{"count":0,"value":[]}""");

        // Act
        await ReadAll(_sut);

        // Assert
        using var document = JsonDocument.Parse(_handler.Requests[1].Body!);
        var fields = document.RootElement.GetProperty("fields").EnumerateArray().Select(f => f.GetString()).ToList();
        fields.Should().Contain([
            "System.Description",
            "Microsoft.VSTS.Common.AcceptanceCriteria",
            "Microsoft.VSTS.TCM.ReproSteps"]);
    }

    [Fact]
    public async Task GetWorkItems_ReturnsWhenTheIdQueryRan()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, """{"queryType":"flat","queryResultType":"workItem","asOf":"2026-11-02T14:00:00Z","workItems":[]}""");

        // Act
        var result = await _sut.GetWorkItems(ProjectName, _lastChangedDate, [], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Count.Should().Be(0);
        (await result.Value.Batches.ToListAsync(TestContext.Current.CancellationToken)).Should().BeEmpty();
        result.Value.AsOf.Should().Be(new DateTimeOffset(2026, 11, 2, 14, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task GetWorkItems_ReturnsTheRichTextAlreadyConverted()
    {
        // Arrange - converted as each batch arrives, so the raw HTML is not held until every batch is read
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(101));
        _handler.EnqueueResponse(HttpStatusCode.OK, """
            {"count":1,"value":[{"id":101,"fields":{"System.Title":"T","System.WorkItemType":"Bug","System.State":"New",
              "System.CreatedBy":{"uniqueName":"a@b.example"},"System.ChangedBy":{"uniqueName":"a@b.example"},
              "System.Description":"<div>Hello <b>there</b><img src=\"data:image/png;base64,AAAA\" alt=\"\"></div>"},
             "multilineFieldsFormat":{"System.Description":"html"}}]}
            """);

        // Act
        var workItems = await ReadAll(_sut);

        // Assert
        workItems.Should().ContainSingle().Which.Fields.Description.Should().Be("Hello **there**");
    }

    [Fact]
    public async Task GetWorkItems_WithAnEmptyFormatMap_KeepsMarkdownAsMarkdown()
    {
        // Arrange - workitemsbatch returns an empty map when the request names its fields, Markdown fields included
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(101));
        _handler.EnqueueResponse(HttpStatusCode.OK, """
            {"count":1,"value":[{"id":101,"fields":{"System.Title":"T","System.WorkItemType":"Bug","System.State":"New",
              "System.CreatedBy":{"uniqueName":"a@b.example"},"System.ChangedBy":{"uniqueName":"a@b.example"},
              "System.Description":"1.  First\n2.  Second"},
             "multilineFieldsFormat":{}}]}
            """);

        // Act
        var workItems = await ReadAll(_sut);

        // Assert
        workItems.Should().ContainSingle().Which.Fields.Description.Should().Be("1.  First\n2.  Second");
    }

    [Fact]
    public async Task GetWorkItems_WhenRichTextIsKeptAsPlainText_LogsTheItemAndField()
    {
        // Arrange - the Markdown parser throws on nesting this deep, so the field keeps its text
        var logger = new FakeLogger<WorkItemService>();
        var sut = new WorkItemService(new HttpClient(_handler), OrganizationUrl, Token, ApiVersion, _timeProvider, logger);
        var markdown = new string('>', 100_000) + " deep";
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(101));
        _handler.EnqueueResponse(HttpStatusCode.OK, $$$"""
            {"count":1,"value":[{"id":101,"fields":{"System.Title":"T","System.WorkItemType":"Bug","System.State":"New",
              "System.CreatedBy":{"uniqueName":"a@b.example"},"System.ChangedBy":{"uniqueName":"a@b.example"},
              "Microsoft.VSTS.Common.AcceptanceCriteria":"{{{markdown}}}"},
             "multilineFieldsFormat":{"Microsoft.VSTS.Common.AcceptanceCriteria":"markdown"}}]}
            """);

        // Act
        await ReadAll(sut);

        // Assert
        logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning)
            .Which.Message.Should().Contain("Microsoft.VSTS.Common.AcceptanceCriteria").And.Contain("101");
    }

    [Fact]
    public async Task GetWorkItems_ReturnsHowManyItemsTheIdQueryFound()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(101, 102, 103));

        // Act
        var result = await _sut.GetWorkItems(ProjectName, _lastChangedDate, [], TestContext.Current.CancellationToken);

        // Assert - no item is read until the batches are
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Count.Should().Be(3);
        _handler.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task GetWorkItems_WhenABatchIsRefused_ThrowsFromTheBatches()
    {
        // Arrange - the id query succeeded, so the failure can only surface where the batch is read
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(101));
        _handler.EnqueueResponse(HttpStatusCode.Unauthorized, """{"message":"access denied"}""");
        var result = await _sut.GetWorkItems(ProjectName, _lastChangedDate, [], TestContext.Current.CancellationToken);

        // Act
        var act = async () => await result.Value.Batches.ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<Exception>().WithMessage("*401*");
    }

    /// <summary>Reads every item <paramref name="sut"/> returns, failing the test if the id query fails.</summary>
    private static async Task<List<WorkItemResponse>> ReadAll(WorkItemService sut)
    {
        var result = await sut.GetWorkItems(ProjectName, _lastChangedDate, [], TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);

        var batches = await result.Value.Batches.ToListAsync(TestContext.Current.CancellationToken);
        return [.. batches.SelectMany(b => b)];
    }

    [Fact]
    public async Task GetRevisionsOfWorkItems_WithAnItemThatFails_SkipsItAndReturnsTheRest()
    {
        // Arrange - the first item is forbidden; the second reads normally
        _handler.EnqueueResponse(HttpStatusCode.Forbidden, """{"message":"TF237111: access denied"}""");
        _handler.EnqueueResponse(HttpStatusCode.OK, """
            {"count":1,"value":[{"id":102,"rev":1,"fields":{"System.ChangedDate":"2026-01-02T10:00:00Z","System.WorkItemType":"Bug","System.State":"New"}}]}
            """);

        // Act
        var result = await _sut.GetRevisionsOfWorkItems([101, 102], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().ContainSingle().Which.Id.Should().Be(102);
    }

    [Fact]
    public async Task GetIdsOfWorkItemsChangedOutsideProjects_QueriesTheOrganizationExcludingEverySyncedProject()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(7, 9));
        var changedSince = new DateTime(2026, 10, 31, 9, 15, 42, DateTimeKind.Utc);

        // Act
        var result = await _sut.GetIdsOfWorkItemsChangedOutsideProjects(["Atlas", "O'Brien Labs"], changedSince, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().Equal(7, 9);
        var request = _handler.Requests.Should().ContainSingle().Subject;
        request.Uri!.AbsolutePath.Should().Be("/acme/_apis/wit/wiql");
        GetWiqlQuery(request.Body!).Should().Be(
            "SELECT [System.Id] FROM WorkItems WHERE [System.TeamProject] NOT IN ('Atlas','O''Brien Labs') AND [System.Id] > 0 AND [System.ChangedDate] > '2026-10-31T09:15:42Z' ORDER BY [System.Id] Asc");
    }

    [Fact]
    public async Task GetIdsOfWorkItemsChangedOutsideProjects_ReadsEveryPage()
    {
        // Arrange - a full page of 10,000 ids means another page may follow
        var firstPage = Enumerable.Range(1, 10_000).ToArray();
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(firstPage));
        _handler.EnqueueResponse(HttpStatusCode.OK, WiqlIdsJson(10_001));

        // Act
        var result = await _sut.GetIdsOfWorkItemsChangedOutsideProjects(["Atlas"], _lastChangedDate, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().HaveCount(10_001);
        GetWiqlQuery(_handler.Requests[1].Body!).Should().Contain("[System.Id] > 10000");
    }

    [Fact]
    public async Task GetIdsOfWorkItemsChangedOutsideProjects_WhenAzureDevOpsFails_ReturnsFailure()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.BadRequest, """{"message":"TF51005: The query references a field that does not exist."}""");

        // Act
        var result = await _sut.GetIdsOfWorkItemsChangedOutsideProjects(["Atlas"], _lastChangedDate, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task CheckWorkItemProjects_ReturnsTheItemsInAnUnsyncedProject()
    {
        // Arrange - project names compare case-insensitively; id 3 no longer exists
        _handler.EnqueueResponse(HttpStatusCode.OK, ProjectsJson((1, "atlas"), (2, "Elsewhere"), (3, null)));

        // Act
        var result = await _sut.CheckWorkItemProjects([1, 2, 3], ["Atlas"], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.OutsideProjects.Should().Equal(2);
        result.Value.NotReturned.Should().Equal(3);
        var request = _handler.Requests.Should().ContainSingle().Subject;
        request.Uri!.AbsolutePath.Should().Be("/acme/_apis/wit/workitemsbatch");
        request.Body.Should().Contain("System.TeamProject").And.Contain("\"omit\"");
    }

    [Fact]
    public async Task CheckWorkItemProjects_ReportsTheNullEntriesOfOmittedItemsAsNotReturned()
    {
        // Arrange - under errorPolicy=omit an item Azure DevOps cannot return arrives as null
        _handler.EnqueueResponse(HttpStatusCode.OK, """{"count":2,"value":[null,{"id":2,"fields":{"System.TeamProject":"Elsewhere"}}]}""");

        // Act
        var result = await _sut.CheckWorkItemProjects([1, 2], ["Atlas"], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.OutsideProjects.Should().Equal(2);
        result.Value.NotReturned.Should().Equal(1);
    }

    [Fact]
    public async Task CheckWorkItemProjects_WhenEveryItemIsReturned_ReportsNoneAsNotReturned()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, ProjectsJson((1, "Atlas"), (2, "Elsewhere")));

        // Act
        var result = await _sut.CheckWorkItemProjects([1, 2], ["Atlas"], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.NotReturned.Should().BeEmpty();
    }

    [Fact]
    public async Task CheckWorkItemProjects_ReportsEachNotReturnedIdOnce_InAscendingOrder()
    {
        // Arrange - ids 3 and 1 are asked for out of order, and 3 twice; each distinct id is sent once
        _handler.EnqueueResponse(HttpStatusCode.OK, ProjectsJson((3, null), (1, null), (2, "Atlas")));

        // Act
        var result = await _sut.CheckWorkItemProjects([3, 1, 3, 2], ["Atlas"], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.NotReturned.Should().Equal(1, 3);
    }

    [Fact]
    public async Task CheckWorkItemProjects_WhenFewerEntriesReturnThanIdsAsked_Fails()
    {
        // Arrange - a body without an entry per id says nothing about the ids it leaves out
        _handler.EnqueueResponse(HttpStatusCode.OK, """{"count":0,"value":[]}""");

        // Act
        var result = await _sut.CheckWorkItemProjects([1, 2], ["Atlas"], TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task CheckWorkItemProjects_WhenAnItemIsReturnedWithoutItsProject_Fails()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, """{"count":1,"value":[{"id":1,"fields":{}}]}""");

        // Act
        var result = await _sut.CheckWorkItemProjects([1], ["Atlas"], TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task CheckWorkItemProjects_Reads200ItemsPerCall()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, ProjectsJson([.. Enumerable.Range(1, 200).Select(id => (id, (string?)null))]));
        _handler.EnqueueResponse(HttpStatusCode.OK, ProjectsJson((201, "Elsewhere")));

        // Act
        var result = await _sut.CheckWorkItemProjects([.. Enumerable.Range(1, 201)], ["Atlas"], TestContext.Current.CancellationToken);

        // Assert
        result.Value.OutsideProjects.Should().Equal(201);
        result.Value.NotReturned.Should().Equal(Enumerable.Range(1, 200));
        _handler.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task CheckWorkItemProjects_WithNoIds_CallsNothing()
    {
        // Act
        var result = await _sut.CheckWorkItemProjects([], ["Atlas"], TestContext.Current.CancellationToken);

        // Assert
        result.Value.OutsideProjects.Should().BeEmpty();
        result.Value.NotReturned.Should().BeEmpty();
        _handler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task GetWorkItemRevisions_WhenNearTheRateLimit_WaitsBeforeReturningThePage()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, RevisionPageJson(isLastBatch: false), new Dictionary<string, string> { ["Retry-After"] = "12" });

        // Act
        var result = await _sut.GetWorkItemRevisions(ProjectName, "watermark-1", [], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _timeProvider.Waits.Should().Equal(TimeSpan.FromSeconds(12));
    }

    [Fact]
    public async Task GetWorkItemRevisions_OnTheLastPage_StillWaits()
    {
        // Arrange - the limit is the identity's, and other projects' reads follow the last page
        _handler.EnqueueResponse(HttpStatusCode.OK, RevisionPageJson(isLastBatch: true), new Dictionary<string, string> { ["Retry-After"] = "12" });

        // Act
        var result = await _sut.GetWorkItemRevisions(ProjectName, "watermark-1", [], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _timeProvider.Waits.Should().Equal(TimeSpan.FromSeconds(12));
    }

    [Fact]
    public async Task GetWorkItemRevisions_WithoutRateLimitHeaders_DoesNotWait()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, RevisionPageJson(isLastBatch: false));

        // Act
        var result = await _sut.GetWorkItemRevisions(ProjectName, "watermark-1", [], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _timeProvider.Waits.Should().BeEmpty();
    }

    [Fact]
    public async Task GetOrganizationWorkItemRevisions_AsksForEachRevisionsProjectAndEveryType()
    {
        // Arrange
        _handler.EnqueueResponse(HttpStatusCode.OK, RevisionPageJson(isLastBatch: true));

        // Act
        var result = await _sut.GetOrganizationWorkItemRevisions(null, null, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var query = Uri.UnescapeDataString(_handler.Requests.Should().ContainSingle().Subject.Uri!.Query);
        query.Should().Contain("System.TeamProject").And.Contain("System.State").And.NotContain("types=");
    }

    private static string RevisionPageJson(bool isLastBatch) =>
        $$$"""{"values":[{"id":101,"rev":1,"fields":{"System.Id":101,"System.Rev":1,"System.ChangedDate":"2026-01-02T10:00:00Z","System.WorkItemType":"Bug","System.State":"New"}}],"isLastBatch":{{{(isLastBatch ? "true" : "false")}}},"continuationToken":"watermark-2"}""";

    /// <summary>A work items batch response; an item with a null project is one Azure DevOps cannot return, a null entry.</summary>
    private static string ProjectsJson(params (int Id, string? Project)[] items)
    {
        var values = string.Join(",", items.Select(i => i.Project is null
            ? "null"
            : $$$"""{"id":{{{i.Id}}},"fields":{"System.Id":{{{i.Id}}},"System.TeamProject":"{{{i.Project}}}"}}"""));
        return $$"""{"count":{{items.Length}},"value":[{{values}}]}""";
    }

    private static string GetWiqlQuery(string requestBody)
    {
        using var document = JsonDocument.Parse(requestBody);
        return document.RootElement.GetProperty("query").GetString()!;
    }

    private static string RecycleBinJson(params int[] ids)
    {
        var items = string.Join(",", ids.Select(id => $$"""{"id":{{id}}}"""));
        return $$"""{"count":{{ids.Length}},"value":[{{items}}]}""";
    }

    private static string WiqlIdsJson(params int[] ids)
    {
        var items = string.Join(",", ids.Select(id => $$"""{"id":{{id}}}"""));
        return $$"""{"queryType":"flat","queryResultType":"workItem","workItems":[{{items}}]}""";
    }
}
