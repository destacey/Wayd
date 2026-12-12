using System.Diagnostics;
using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Identity;
using Wayd.Infrastructure;
using Wayd.Infrastructure.Auth.Local;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Web.Api.IntegrationTests.Infrastructure;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// A hub connection made with a personal access token lasts a bounded time, like one made with a Wayd JWT: it is
/// closed when its sign-in expires, unless the client refreshes it with the token, which checks the token again.
/// Checked against the booted host, since it is the hub's connection options, the authorization policy and the token
/// scheme together that decide.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class PersonalAccessTokenHubConnectionTests(WaydSqlServerApiFactory factory)
{
    private const string HubPath = $"{ServiceEndpoints.HubsPathPrefix}/planning-poker";

    /// <summary>How long a test waits for the server to close an expired connection, which it checks about once a second.</summary>
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(30);

    private readonly WaydSqlServerApiFactory _factory = factory;

    [Fact]
    public async Task Negotiate_WithAPersonalAccessToken_ReportsOneJwtLifetime()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (_, token) = await CreateToken(Duration.FromDays(30), ct);
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(AuthConstants.ApiKeyHeaderName, token);
        var jwtLifetime = TimeSpan.FromMinutes(
            _factory.Services.GetRequiredService<IConfiguration>().GetSection(LocalJwtSettings.SectionName).Get<LocalJwtSettings>()!.TokenExpirationInMinutes);

        // Act
        using var response = await client.PostAsync($"{HubPath}/negotiate?negotiateVersion=1", null, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        using var negotiation = JsonDocument.Parse(body);
        negotiation.RootElement.TryGetProperty("tokenLifetimeSeconds", out var lifetime).Should().BeTrue(body);
        TimeSpan.FromSeconds(lifetime.GetDouble()).Should().BeCloseTo(jwtLifetime, TimeSpan.FromMinutes(1), body);
    }

    [Fact]
    public async Task AConnectionMadeWithAPersonalAccessToken_IsClosed_WhenItsSignInExpires()
    {
        // Arrange — the token expires before one JWT lifetime, so it bounds the connection
        var ct = TestContext.Current.CancellationToken;
        var (_, token) = await CreateToken(Duration.FromSeconds(5), ct);
        await using var connection = Connect(token);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        await connection.StartAsync(ct);
        var connectedFor = Stopwatch.StartNew();

        // Act
        var finished = await Task.WhenAny(closed.Task, Task.Delay(CloseTimeout, ct));

        // Assert
        finished.Should().BeSameAs(closed.Task, "the server closes a connection whose sign-in has expired");
        connection.State.Should().Be(HubConnectionState.Disconnected);
        connectedFor.Elapsed.Should().BeGreaterThan(TimeSpan.FromSeconds(2), "it was open until the token expired");
    }

    [Fact]
    public async Task Refresh_WithAPersonalAccessToken_ChecksTheTokenAgain()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (tokenId, token) = await CreateToken(Duration.FromDays(30), ct);
        await using var connection = Connect(token);
        await connection.StartAsync(ct);

        // Act
        var whileValid = await Record(() => connection.RefreshAuthenticationAsync(ct));
        await Revoke(tokenId, ct);
        var onceRevoked = await Record(() => connection.RefreshAuthenticationAsync(ct));

        // Assert
        whileValid.Should().BeNull();
        onceRevoked.Should().NotBeNull("a revoked token cannot extend the connection it made");
    }

    private HubConnection Connect(string token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, HubPath), options =>
            {
                // The test server serves HTTP only, so long polling rather than WebSockets.
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.Headers[AuthConstants.ApiKeyHeaderName] = token;
            })
            .Build();

    private static async Task<Exception?> Record(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    /// <summary>Creates a user and a personal access token of theirs that expires after <paramref name="lifetime"/>.</summary>
    private async Task<(Guid TokenId, string Token)> CreateToken(Duration lifetime, CancellationToken cancellationToken)
    {
        var user = await _factory.CreateAuthenticatedClient();
        user.Client.Dispose();

        using var scope = _factory.Services.CreateScope();
        var hashing = scope.ServiceProvider.GetRequiredService<ITokenHashingService>();
        var now = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>().Now;

        var plainToken = hashing.GenerateToken();
        var (identifier, hash) = hashing.HashToken(plainToken);
        var token = PersonalAccessToken.Create(
            "Hub client",
            identifier,
            hash,
            user.UserId,
            now.Plus(lifetime),
            // A read-only token is refused negotiate, which is a POST (TokenScopeRequirement).
            TokenScope.Write,
            EventActor.User(user.UserId),
            now).Value;

        var dbContext = scope.ServiceProvider.GetRequiredService<WaydDbContext>();
        dbContext.PersonalAccessTokens.Add(token);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (token.Id, plainToken);
    }

    private async Task Revoke(Guid tokenId, CancellationToken cancellationToken)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WaydDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>().Now;

        var token = await dbContext.PersonalAccessTokens.FindAsync([tokenId], cancellationToken);
        token!.Revoke(token.UserId, EventActor.User(token.UserId), now).IsSuccess.Should().BeTrue();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
