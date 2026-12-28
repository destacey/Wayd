using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events.DemandManagement;
using Wayd.Common.Domain.Events.Discussions;
using Wayd.Web.Api.Controllers.Admin;
using Wayd.Web.Api.Models.Admin.Messaging;
using Wayd.Web.Api.IntegrationTests.Infrastructure;
using Wolverine;
using Wolverine.Persistence.Durability;
using Wolverine.Util;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// MessagingController against the real Wolverine SQL Server message store: counts, dead-letter
/// query/detail, replay, and discard. Dead letters are seeded through Wolverine's own
/// <see cref="IMessageInbox.MoveToDeadLetterStorageAsync"/> (the same path a real handler failure takes
/// after the retry policy is exhausted) rather than raw SQL, so the tests do not pin the envelope table
/// schema. The seeded envelopes use a fictional message type with no handler, so a replayed envelope
/// that the durability agent picks up cannot trigger real application handlers.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class MessagingControllerTests(WaydSqlServerApiFactory factory)
{
    private readonly WaydSqlServerApiFactory _factory = factory;

    [Fact]
    public async Task GetCounts_ReturnsPersistedCountsSnapshot()
    {
        // Arrange
        var controller = CreateController();

        // Act
        var response = await controller.GetCounts();

        // Assert
        var counts = Assert.IsType<MessagingCountsResponse>(Assert.IsType<OkObjectResult>(response.Result).Value);
        Assert.True(counts.Incoming >= 0);
        Assert.True(counts.DeadLetter >= 0);
    }

    [Fact]
    public async Task GetDeadLetters_ReturnsSeededEnvelope_AndDetailExposesBody()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var controller = CreateController();
        var envelopeId = await SeedDeadLetter(ct);

        // Act
        var listResponse = await controller.GetDeadLetters(ct, pageSize: 500);
        var detailResponse = await controller.GetDeadLetterById(envelopeId, ct);

        // Assert — the seeded envelope shows up in the page with its failure metadata...
        var page = Assert.IsType<PagedResponse<DeadLetterMessageResponse>>(Assert.IsType<OkObjectResult>(listResponse.Result).Value);
        Assert.True(page.TotalCount >= 1);
        var summary = Assert.Single(page.Items, i => i.Id == envelopeId);
        Assert.Equal(FakeMessageType, summary.MessageType);
        Assert.Equal(typeof(InvalidOperationException).FullName, summary.ExceptionType);
        Assert.Equal("Simulated handler failure", summary.ExceptionMessage);

        // ...and the detail endpoint surfaces the serialized JSON body.
        var detail = Assert.IsType<DeadLetterMessageDetailsResponse>(Assert.IsType<OkObjectResult>(detailResponse.Result).Value);
        Assert.Equal(envelopeId, detail.Id);
        Assert.NotNull(detail.Body);
        Assert.Contains("\"marker\"", detail.Body);
    }

    [Fact]
    public async Task GetDeadLetters_ReadsEachPageInTurn()
    {
        // Arrange — a type of its own, so dead letters other tests seed do not land on these pages
        var ct = TestContext.Current.CancellationToken;
        var controller = CreateController();
        var messageType = $"{FakeMessageType}.Paging.{Guid.NewGuid():N}";
        var seeded = new[] { await SeedDeadLetter(ct, messageType), await SeedDeadLetter(ct, messageType) };

        // Act
        var first = await controller.GetDeadLetters(ct, messageType: messageType, page: 1, pageSize: 1);
        var second = await controller.GetDeadLetters(ct, messageType: messageType, page: 2, pageSize: 1);

        // Assert — page 2 is the second message, not the first again
        var firstPage = Assert.IsType<PagedResponse<DeadLetterMessageResponse>>(Assert.IsType<OkObjectResult>(first.Result).Value);
        var secondPage = Assert.IsType<PagedResponse<DeadLetterMessageResponse>>(Assert.IsType<OkObjectResult>(second.Result).Value);
        Assert.Equal(2, secondPage.TotalCount);
        Assert.Equal(2, secondPage.PageNumber);
        Assert.Equal(
            seeded.Order(),
            new[] { Assert.Single(firstPage.Items).Id, Assert.Single(secondPage.Items).Id }.Order());
    }

    /// <summary>
    /// The intake request message is never replayed here, so its real type reaches no handler.
    /// </summary>
    [Fact]
    public async Task ADeadLetterAboutAnIntakeRequest_ShowsItsContent_OnlyWhileDemandManagementIsElevated()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var messageType = typeof(IntakeRequestCreatedEventV2).ToMessageTypeName();
        var id = await SeedDeadLetter(ct, messageType);
        var other = await SeedDeadLetter(ct);
        var admin = await _factory.CreateAuthenticatedClient(
            ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.Messaging),
            ApplicationPermissions.PermissionFor(ElevationArea.DemandManagement)!,
            ApplicationPermissions.PermissionFor(ElevationArea.Roadmaps)!);
        var readToken = await TokenOf(admin, "Read");
        var writeToken = await TokenOf(admin, "Write");

        // Act
        var before = await ContentOf(admin.Client, id, messageType);
        var unrelated = await ContentOf(admin.Client, other, FakeMessageType);
        await admin.Client.Elevate(ElevationArea.Roadmaps);
        var withAnotherArea = await ContentOf(admin.Client, id, messageType);
        (await admin.Client.PostAsJsonAsync("/api/user-management/elevation/areas", new { areas = new[] { "DemandManagement" } }, ct)).EnsureSuccessStatusCode();
        var elevated = await ContentOf(admin.Client, id, messageType);
        var throughAReadToken = await ContentOf(readToken, id, messageType);
        var throughAWriteToken = await ContentOf(writeToken, id, messageType);

        // Assert
        var hidden = new Content(ListedError: false, Error: false, Body: false, HiddenArea: "DemandManagement");
        var shown = new Content(ListedError: true, Error: true, Body: true, HiddenArea: null);
        Assert.Equal(hidden, before);
        Assert.Equal(shown, unrelated);
        Assert.Equal(hidden, withAnotherArea);
        Assert.Equal(shown, elevated);
        Assert.Equal(hidden, throughAReadToken);
        Assert.Equal(hidden, throughAWriteToken);
    }

    [Fact]
    public async Task ADeadLetterAboutAPost_IsHidden_OnlyWhenThePostIsOnAnIntakeRequest()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var messageType = typeof(DiscussionMessagePostedEvent).ToMessageTypeName();
        var onARequest = await SeedDeadLetter(ct, messageType, new { channelType = "demand.intake-request" });
        var onAProject = await SeedDeadLetter(ct, messageType, new { channelType = "ppm.project" });
        var admin = await _factory.CreateAuthenticatedClient(
            ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.Messaging));

        // Act
        var request = await ContentOf(admin.Client, onARequest, messageType);
        var project = await ContentOf(admin.Client, onAProject, messageType);

        // Assert
        Assert.Equal(new Content(ListedError: false, Error: false, Body: false, HiddenArea: "DemandManagement"), request);
        Assert.Equal(new Content(ListedError: true, Error: true, Body: true, HiddenArea: null), project);
    }

    [Fact]
    public async Task AHiddenDeadLetter_CanBeDiscarded_WithoutAdminAccess()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var id = await SeedDeadLetter(ct, typeof(IntakeRequestCreatedEventV2).ToMessageTypeName());
        var admin = await _factory.CreateAuthenticatedClient(
            ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.Messaging),
            ApplicationPermission.NameFor(ApplicationAction.Delete, ApplicationResource.Messaging));

        // Act
        var response = await admin.Client.PostAsJsonAsync("/api/admin/messaging/dead-letters/discard", new { ids = new[] { id } }, ct);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
        var afterwards = await admin.Client.GetAsync($"/api/admin/messaging/dead-letters/{id}", ct);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, afterwards.StatusCode);
    }

    /// <summary>Which of a dead letter's content the list and its details return.</summary>
    private sealed record Content(bool ListedError, bool Error, bool Body, string? HiddenArea);

    private static async Task<Content> ContentOf(HttpClient client, Guid id, string messageType)
    {
        var ct = TestContext.Current.CancellationToken;
        var list = await client.GetFromJsonAsync<JsonElement>(
            $"/api/admin/messaging/dead-letters?pageSize=500&messageType={Uri.EscapeDataString(messageType)}", ct);
        var listed = Assert.Single(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == id);
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/admin/messaging/dead-letters/{id}", ct);

        Assert.Equal(Text(detail, "hiddenArea"), Text(listed, "hiddenArea"));
        return new Content(
            Text(listed, "exceptionMessage") is not null,
            Text(detail, "exceptionMessage") is not null,
            Text(detail, "body") is not null,
            Text(detail, "hiddenArea"));

        static string? Text(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value) ? value.GetString() : null;
    }

    private async Task<HttpClient> TokenOf(AuthenticatedClient user, string scope)
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await user.Client.PostAsJsonAsync("/api/user-management/personal-access-tokens", new
        {
            name = $"Messaging {scope}",
            expiresAt = SystemClock.Instance.GetCurrentInstant().Plus(Duration.FromDays(7)).ToString(),
            scope,
        }, ct);
        response.EnsureSuccessStatusCode();

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("x-api-key", (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("token").GetString());
        return client;
    }

    [Fact]
    public async Task GetDeadLetterById_UnknownId_ReturnsNotFound()
    {
        // Arrange
        var controller = CreateController();

        // Act
        var response = await controller.GetDeadLetterById(Guid.NewGuid(), TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<NotFoundResult>(response.Result);
    }

    [Fact]
    public async Task ReplayDeadLetters_MarksEnvelopeReplayable()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var controller = CreateController();
        var envelopeId = await SeedDeadLetter(ct);

        // Act
        var response = await controller.ReplayDeadLetters(
            new DeadLetterMessagesRequest { Ids = [envelopeId] }, ct);

        // Assert — accepted, and the envelope is now marked replayable OR already swept back to the
        // incoming queue by the durability agent (a race we tolerate rather than flake on: both states
        // are the successful outcome of a replay).
        Assert.IsType<AcceptedResult>(response);
        var store = _factory.Services.GetRequiredService<IMessageStore>();
        var envelope = await store.DeadLetters.DeadLetterEnvelopeByIdAsync(envelopeId, null);
        Assert.True(envelope is null || envelope.Replayable);
    }

    [Fact]
    public async Task DiscardDeadLetters_DeletesEnvelope()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var controller = CreateController();
        var envelopeId = await SeedDeadLetter(ct);

        // Act
        var response = await controller.DiscardDeadLetters(
            new DeadLetterMessagesRequest { Ids = [envelopeId] }, ct);

        // Assert — gone from the store entirely.
        Assert.IsType<NoContentResult>(response);
        var detailResponse = await controller.GetDeadLetterById(envelopeId, ct);
        Assert.IsType<NotFoundResult>(detailResponse.Result);
    }

    [Fact]
    public async Task ReplayAndDiscard_WithNullOrEmptyIds_ReturnBadRequest()
    {
        // Arrange — the Ids property initializer does not survive an explicit {"ids": null} payload,
        // so both action guards must handle null as well as empty.
        var ct = TestContext.Current.CancellationToken;
        var controller = CreateController();

        // Act
        var replayNull = await controller.ReplayDeadLetters(new DeadLetterMessagesRequest { Ids = null! }, ct);
        var replayEmpty = await controller.ReplayDeadLetters(new DeadLetterMessagesRequest(), ct);
        var discardNull = await controller.DiscardDeadLetters(new DeadLetterMessagesRequest { Ids = null! }, ct);
        var discardEmpty = await controller.DiscardDeadLetters(new DeadLetterMessagesRequest(), ct);

        // Assert
        Assert.IsType<BadRequestObjectResult>(replayNull);
        Assert.IsType<BadRequestObjectResult>(replayEmpty);
        Assert.IsType<BadRequestObjectResult>(discardNull);
        Assert.IsType<BadRequestObjectResult>(discardEmpty);
    }

    /// <summary>
    /// A fictional, handler-less message type. Wolverine stores the dead letter regardless of whether
    /// the type resolves, and a replay of it can never dispatch into real application code.
    /// </summary>
    private const string FakeMessageType = "Wayd.Web.Api.IntegrationTests.FakeDeadLetterMessage";

    private MessagingController CreateController()
    {
        var store = _factory.Services.GetRequiredService<IMessageStore>();
        var principal = _factory.Services.CreateScope().ServiceProvider.GetRequiredService<ICurrentPrincipal>();
        return new MessagingController(store, principal)
        {
            // ProblemDetailsExtensions.ForBadRequest reads the request/trace info off HttpContext.
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    private async Task<Guid> SeedDeadLetter(CancellationToken ct, string messageType = FakeMessageType, object? body = null)
    {
        _ = ct; // MoveToDeadLetterStorageAsync has no cancellable overload.

        var store = _factory.Services.GetRequiredService<IMessageStore>();

        var envelope = new Envelope
        {
            Id = Guid.NewGuid(),
            MessageType = messageType,
            Data = JsonSerializer.SerializeToUtf8Bytes(body ?? new { marker = "dead-letter-integration-test" }),
            ContentType = "application/json",
            Destination = new Uri("local://durable/"),
            SentAt = DateTimeOffset.UtcNow,
        };

        await store.Inbox.MoveToDeadLetterStorageAsync(
            envelope, new InvalidOperationException("Simulated handler failure"));

        return envelope.Id;
    }
}
