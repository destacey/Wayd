using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NodaTime.Testing;
using Wayd.Common.Application.Identity;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Identity;
using Wayd.Infrastructure.Auth.Local;
using Wayd.Infrastructure.Auth.PersonalAccessToken;
using Wayd.Infrastructure.Common.Services;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Tests.Shared;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Auth.PersonalAccessToken;

/// <summary>
/// The handler finds the token and its user with EF queries, so it runs against real SQL Server.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class PersonalAccessTokenAuthenticationHandlerTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 3, 1, 12, 0, 0);
    private const int JwtLifetimeMinutes = 45;

    private readonly SqlServerDbContextFixture _fixture = fixture;
    private readonly TokenHashingService _hashing = new();

    private async Task<string> SeedToken(Instant expiresAt, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "user@acme.example",
            NormalizedUserName = "USER@ACME.EXAMPLE",
            Email = "user@acme.example",
            NormalizedEmail = "USER@ACME.EXAMPLE",
            SecurityStamp = Guid.NewGuid().ToString(),
            IsActive = true,
            LoginProvider = LoginProviders.Wayd,
        };

        var plainToken = _hashing.GenerateToken();
        var (identifier, hash) = _hashing.HashToken(plainToken);

        var token = Wayd.Common.Domain.Identity.PersonalAccessToken.Create(
            "Build agent",
            identifier,
            hash,
            user.Id,
            expiresAt,
            TokenScope.Write,
            EventActor.User(user.Id),
            Now.Minus(Duration.FromDays(1))).Value;

        context.Set<ApplicationUser>().Add(user);
        context.PersonalAccessTokens.Add(token);
        await context.SaveChangesAsync(cancellationToken);

        return plainToken;
    }

    /// <param name="jwtLifetimeMinutes">The configured Wayd JWT lifetime, or null to leave it unset.</param>
    private async Task<AuthenticateResult> Authenticate(string plainToken, string path, int? jwtLifetimeMinutes = JwtLifetimeMinutes)
    {
        await using var services = new ServiceCollection()
            .AddScoped(_ => _fixture.CreateContext())
            .BuildServiceProvider();
        await using var dbContext = _fixture.CreateContext();

        var settings = new Dictionary<string, string?>();
        if (jwtLifetimeMinutes is int minutes)
            settings[$"{LocalJwtSettings.SectionName}:{nameof(LocalJwtSettings.TokenExpirationInMinutes)}"] = minutes.ToString(CultureInfo.InvariantCulture);

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var options = new Mock<IOptionsMonitor<AuthenticationSchemeOptions>>();
        options.Setup(o => o.Get(It.IsAny<string>())).Returns(new AuthenticationSchemeOptions());

        var handler = new PersonalAccessTokenAuthenticationHandler(
            options.Object,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            dbContext,
            _hashing,
            new TestingDateTimeProvider(new FakeClock(Now)),
            new LastSeenWriter(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<LastSeenWriter>.Instance),
            configuration);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = path;
        httpContext.Request.Headers[AuthConstants.ApiKeyHeaderName] = plainToken;

        await handler.InitializeAsync(
            new AuthenticationScheme(AuthConstants.PersonalAccessTokenScheme, null, typeof(PersonalAccessTokenAuthenticationHandler)),
            httpContext);

        return await handler.AuthenticateAsync();
    }

    [Theory]
    [InlineData("/hubs/planning-poker")]
    [InlineData("/hubs/story-maps/negotiate")]
    [InlineData("/hubs/story-maps/refresh")]
    public async Task Authenticate_HubRequest_ExpiresAfterOneJwtLifetime(string path)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetIdentityData(ct);
        var token = await SeedToken(Now.Plus(Duration.FromDays(30)), ct);

        // Act
        var result = await Authenticate(token, path);

        // Assert
        result.Succeeded.Should().BeTrue();
        result.Properties!.ExpiresUtc.Should().Be(Now.Plus(Duration.FromMinutes(JwtLifetimeMinutes)).ToDateTimeOffset());
    }

    [Fact]
    public async Task Authenticate_HubRequestWithTokenExpiringSooner_ExpiresWithTheToken()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetIdentityData(ct);
        var tokenExpiresAt = Now.Plus(Duration.FromMinutes(10));
        var token = await SeedToken(tokenExpiresAt, ct);

        // Act
        var result = await Authenticate(token, "/hubs/planning-poker");

        // Assert
        result.Succeeded.Should().BeTrue();
        result.Properties!.ExpiresUtc.Should().Be(tokenExpiresAt.ToDateTimeOffset());
    }

    [Fact]
    public async Task Authenticate_HubRequestWithNoJwtLifetimeConfigured_ExpiresAfterTheDefaultLifetime()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetIdentityData(ct);
        var token = await SeedToken(Now.Plus(Duration.FromDays(30)), ct);

        // Act
        var result = await Authenticate(token, "/hubs/planning-poker", jwtLifetimeMinutes: null);

        // Assert
        result.Succeeded.Should().BeTrue();
        result.Properties!.ExpiresUtc.Should().Be(
            Now.Plus(Duration.FromMinutes(new LocalJwtSettings().TokenExpirationInMinutes)).ToDateTimeOffset());
    }

    [Theory]
    [InlineData("/api/work/workspaces")]
    [InlineData("/hubsx")]
    public async Task Authenticate_NonHubRequest_HasNoExpiry(string path)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetIdentityData(ct);
        var token = await SeedToken(Now.Plus(Duration.FromDays(30)), ct);

        // Act
        var result = await Authenticate(token, path);

        // Assert
        result.Succeeded.Should().BeTrue();
        result.Properties!.ExpiresUtc.Should().BeNull();
    }
}
