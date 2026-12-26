using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FeatureManagement;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Infrastructure.Auth.Permissions;
using Wayd.Infrastructure.SignalR;
using Wayd.Planning.Application.PokerSessions;

namespace Wayd.Infrastructure.Tests.Sut.SignalR;

/// <summary>
/// Covers how <see cref="PlanningPokerHub.JoinSession"/> resolves a participant from their claims.
/// The display name is composed from the first-name and surname claims, which both Entra and the
/// Wayd JWT emit, with email as a final fallback; the employee id rides along so clients can open
/// the person's record. Anonymous/userless connections must not be registered as participants.
///
/// Also covers the guards on group membership: broadcasts carry session content, so a connection must
/// not join a session's group without the View permission, while the feature is off, or when the session
/// does not admit the user.
/// </summary>
public class PlanningPokerHubTests
{
    private const string TestUserId = "user-123";
    private const string EntraDisplayName = "Jane Smith";
    private const string WaydFirstName = "Jane";
    private const string WaydSurname = "Smith";
    private const string TestEmployeeId = "8f2c1b40-0000-4000-a000-000000000001";
    private const string TestEmail = "jane@example.com";

    private static (PlanningPokerHub Hub, Mock<ISingleClientProxy> CallerProxy, Mock<IGroupManager> Groups) BuildHub(
        ClaimsPrincipal user,
        string? connectionId = null,
        bool featureEnabled = true,
        bool sessionAdmits = true,
        bool sessionAdmitsOnceJoined = true,
        bool sessionAdmitsOnRefresh = true,
        Mock<IPokerSessionAccess>? access = null,
        CancellationToken connectionAborted = default)
    {
        connectionId ??= Guid.NewGuid().ToString();

        var mockContext = new Mock<HubCallerContext>();
        mockContext.Setup(c => c.ConnectionId).Returns(connectionId);
        mockContext.Setup(c => c.User).Returns(user);
        mockContext.Setup(c => c.Items).Returns(new Dictionary<object, object?>());
        mockContext.Setup(c => c.ConnectionAborted).Returns(connectionAborted);

        var mockGroups = new Mock<IGroupManager>();
        mockGroups
            .Setup(g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockGroups
            .Setup(g => g.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // IHubCallerClients.Caller returns ISingleClientProxy (a refinement of IClientProxy
        // that also supports invoke-with-result). The hub only uses SendAsync, but we must
        // satisfy the property's return type, hence the more specific mock.
        var callerProxy = new Mock<ISingleClientProxy>();
        callerProxy
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var othersProxy = new Mock<IClientProxy>();
        othersProxy
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var mockClients = new Mock<IHubCallerClients>();
        mockClients.Setup(c => c.Caller).Returns(callerProxy.Object);
        mockClients.Setup(c => c.OthersInGroup(It.IsAny<string>())).Returns(othersProxy.Object);
        mockClients.Setup(c => c.Group(It.IsAny<string>())).Returns(othersProxy.Object);

        var featureManager = new Mock<IFeatureManager>();
        featureManager
            .Setup(f => f.IsEnabledAsync(FeatureFlags.Names.PlanningPoker))
            .ReturnsAsync(featureEnabled);

        if (access is null)
        {
            // In the order the hub asks; any later question is admitted.
            var answers = new Queue<bool>([sessionAdmits, sessionAdmitsOnceJoined, sessionAdmitsOnRefresh]);
            access = new Mock<IPokerSessionAccess>();
            access
                .Setup(a => a.CanUserAccess(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => answers.Count > 0 ? answers.Dequeue() : true);
        }

        var hub = new PlanningPokerHub(featureManager.Object, access.Object, NullLogger<PlanningPokerHub>.Instance)
        {
            Context = mockContext.Object,
            Groups = mockGroups.Object,
            Clients = mockClients.Object,
        };

        return (hub, callerProxy, mockGroups);
    }

    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims)
    {
        var identity = new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "TestAuth");
        return new ClaimsPrincipal(identity);
    }

    /// <summary>
    /// Verifies that JoinSession sent the participant list to the caller with the expected
    /// display name. SendAsync is an extension over <c>SendCoreAsync(method, object?[] args, ct)</c>,
    /// so the participants array arrives as the single element of <c>args</c>.
    /// </summary>
    private static void AssertParticipantBroadcastWithName(Mock<ISingleClientProxy> callerProxy, string expectedName)
    {
        callerProxy.Verify(
            p => p.SendCoreAsync(
                "ParticipantList",
                It.Is<object?[]>(args => args.Length == 1 && ContainsParticipantWithName(args[0], expectedName)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private static void AssertParticipantBroadcastWithEmployeeId(
        Mock<ISingleClientProxy> callerProxy,
        string? expectedEmployeeId)
    {
        callerProxy.Verify(
            p => p.SendCoreAsync(
                "ParticipantList",
                It.Is<object?[]>(args =>
                    args.Length == 1 && ContainsParticipantWithEmployeeId(args[0], expectedEmployeeId)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private static bool ContainsParticipantWithEmployeeId(
        object? participantsArg,
        string? expectedEmployeeId)
    {
        if (participantsArg is not System.Collections.IEnumerable enumerable) return false;
        foreach (var p in enumerable)
        {
            if (p is null) continue;
            var prop = p.GetType().GetProperty("EmployeeId");
            if (prop?.GetValue(p) as string == expectedEmployeeId) return true;
        }
        return false;
    }

    private static bool ContainsParticipantWithName(object? participantsArg, string expectedName)
    {
        if (participantsArg is not System.Collections.IEnumerable enumerable) return false;
        foreach (var p in enumerable)
        {
            if (p is null) continue;
            var nameProp = p.GetType().GetProperty("Name");
            if (nameProp?.GetValue(p) as string == expectedName) return true;
        }
        return false;
    }

    [Fact]
    public void JoinSession_RequiresTheViewPokerSessionsPermission()
    {
        // Arrange — SignalR enforces the policy before the method runs, so the attribute is the check.
        var method = typeof(PlanningPokerHub).GetMethod(nameof(PlanningPokerHub.JoinSession))!;

        // Act
        var attribute = method.GetCustomAttribute<MustHavePermissionAttribute>();

        // Assert
        attribute.Should().NotBeNull();
        attribute!.Policy.Should().Be("Permissions.PokerSessions.View");
        PlanningPokerHub.JoinPermission.Should().Be(attribute.Policy, "the revoker rechecks the permission the join demands");
    }

    [Fact]
    public async Task JoinSession_WithFeatureDisabled_DoesNotJoinTheGroup()
    {
        // Arrange — the hub is mapped regardless of the flag, and [FeatureGate] never runs for a hub method.
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Name, WaydFirstName),
            (ClaimTypes.Surname, WaydSurname));
        var (hub, callerProxy, groups) = BuildHub(user, featureEnabled: false);

        // Act
        await hub.JoinSession(Guid.NewGuid());

        // Assert
        groups.Verify(
            g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        callerProxy.Verify(
            p => p.SendCoreAsync("ParticipantList", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task JoinSession_WhenTheSessionDoesNotAdmitTheUser_IsRefusedAsNotFound()
    {
        // Arrange — a private session's broadcasts must reach only the people it admits.
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Name, WaydFirstName),
            (ClaimTypes.Surname, WaydSurname));
        var (hub, callerProxy, groups) = BuildHub(user, sessionAdmits: false);

        // Act
        var act = () => hub.JoinSession(Guid.NewGuid());

        // Assert
        await act.Should().ThrowAsync<HubException>().WithMessage("Poker session not found.");
        groups.Verify(
            g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        callerProxy.Verify(
            p => p.SendCoreAsync("ParticipantList", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task JoinSession_WhenAccessIsLostWhileJoining_LeavesTheGroupAndIsRefused()
    {
        // Arrange — the session turns private between the check and the group add, so its eviction missed this connection.
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Name, WaydFirstName),
            (ClaimTypes.Surname, WaydSurname));
        var connectionId = Guid.NewGuid().ToString();
        var sessionId = Guid.NewGuid();
        var (hub, _, groups) = BuildHub(user, connectionId, sessionAdmitsOnceJoined: false);

        // Act
        var act = () => hub.JoinSession(sessionId);

        // Assert
        await act.Should().ThrowAsync<HubException>().WithMessage("Poker session not found.");
        groups.Verify(
            g => g.RemoveFromGroupAsync(connectionId, It.Is<string>(k => k.Contains(sessionId.ToString())), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void AdministerPermission_IsThePokerAdministerPermission()
    {
        // Assert — the revoker rechecks a role that loses it, so it must be the permission the session reads.
        PlanningPokerHub.AdministerPermission.Should().Be("Permissions.PokerSessions.Administer");
        IRealtimeAccessRevoker.JoinPermissions.Should().Contain(PlanningPokerHub.AdministerPermission);
    }

    [Fact]
    public async Task JoinSession_WithUnresolvableIdentity_DoesNotJoinTheGroup()
    {
        // Group membership is what delivers the session's broadcasts, and a participant nobody
        // else can see is its own problem in a live estimation session.
        var sessionId = Guid.NewGuid();
        var user = Principal((ClaimTypes.NameIdentifier, TestUserId));
        var (hub, callerProxy, groups) = BuildHub(user, connectionId: "conn-1");

        await hub.JoinSession(sessionId);

        groups.Verify(
            g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        callerProxy.Verify(
            p => p.SendCoreAsync("ParticipantList", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task JoinSession_IncludesTheEmployeeId_SoClientsCanOpenThePersonsRecord()
    {
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Name, WaydFirstName),
            ("EmployeeId", TestEmployeeId));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        AssertParticipantBroadcastWithEmployeeId(callerProxy, TestEmployeeId);
    }

    [Fact]
    public async Task JoinSession_WithNoEmployeeLink_SendsANullEmployeeId()
    {
        // An account need not be linked to an employee; clients drop the affordance rather
        // than linking to a record that does not exist.
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Name, WaydFirstName));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        AssertParticipantBroadcastWithEmployeeId(callerProxy, null);
    }

    [Fact]
    public async Task JoinSession_ComposesTheNameFromFirstNameAndSurname()
    {
        // Both Entra and the Wayd JWT emit these two claims, so presence composes the display
        // name rather than depending on a single claim only one provider supplies.
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Name, WaydFirstName),
            (ClaimTypes.Surname, WaydSurname));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        AssertParticipantBroadcastWithName(callerProxy, EntraDisplayName);
    }

    [Fact]
    public async Task JoinSession_WithNoSurname_UsesTheFirstNameAlone()
    {
        // A user whose surname is unset is still displayable — better a first name than an
        // email address.
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Name, WaydFirstName),
            (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        AssertParticipantBroadcastWithName(callerProxy, WaydFirstName);
    }

    [Fact]
    public async Task JoinSession_WithOnlyASurname_FallsBackToEmail()
    {
        // A lone surname would render as a name missing its start, so it is ignored.
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Surname, WaydSurname),
            (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        AssertParticipantBroadcastWithName(callerProxy, TestEmail);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task JoinSession_WithBlankClaimTypesName_FallsBackToEmail(string blankFirstName)
    {
        // TokenService emits ClaimTypes.Name as (user.FirstName ?? string.Empty). For a
        // Wayd user with no first name set, that claim is present but blank. A plain
        // null-coalescing fallback would latch onto the empty string and skip email,
        // making the user undisplayable. The hub must treat blank as "absent".
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Name, blankFirstName),
            (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        AssertParticipantBroadcastWithName(callerProxy, TestEmail);
    }

    [Fact]
    public async Task JoinSession_WithOnlyEmailClaim_FallsBackToEmail()
    {
        // Last-resort fallback: a token that has neither "name" nor ClaimTypes.Name still
        // yields a usable display value rather than dropping the participant entirely.
        var user = Principal(
            (ClaimTypes.NameIdentifier, TestUserId),
            (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        AssertParticipantBroadcastWithName(callerProxy, TestEmail);
    }

    [Fact]
    public async Task JoinSession_WithMissingUserId_DoesNotBroadcast()
    {
        // No NameIdentifier claim → no userId → silent return without registering presence.
        // Asserting the SendCoreAsync for "ParticipantList" was never called proves we
        // bailed before the participant-tracking and broadcast block.
        var user = Principal(
            ("name", EntraDisplayName),
            (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        callerProxy.Verify(
            p => p.SendCoreAsync("ParticipantList", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task JoinSession_WithNoNameOrEmailClaim_DoesNotBroadcast()
    {
        // userId present but every display-name source is empty → bail before participant
        // tracking, as for an unauthenticated connection.
        var user = Principal((ClaimTypes.NameIdentifier, TestUserId));
        var (hub, callerProxy, _) = BuildHub(user);

        await hub.JoinSession(Guid.NewGuid());

        callerProxy.Verify(
            p => p.SendCoreAsync("ParticipantList", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task OnAuthenticationRefreshedAsync_SessionStillAdmits_KeepsTheConnection()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var connectionId = Guid.NewGuid().ToString();
        var user = Principal((ClaimTypes.NameIdentifier, TestUserId), (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, groups) = BuildHub(user, connectionId);
        await hub.JoinSession(sessionId);

        // Act
        await hub.OnAuthenticationRefreshedAsync();

        // Assert
        groups.Verify(g => g.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        callerProxy.Verify(p => p.SendCoreAsync("AccessRevoked", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Never);
        PresenceHub.ConnectionsOf<PlanningPokerHub>(TestUserId).Should().Contain((connectionId, sessionId.ToString(), true));
    }

    [Fact]
    public async Task OnAuthenticationRefreshedAsync_SessionNoLongerAdmits_EvictsTheConnection()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var connectionId = Guid.NewGuid().ToString();
        var user = Principal((ClaimTypes.NameIdentifier, TestUserId), (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, groups) = BuildHub(user, connectionId, sessionAdmitsOnRefresh: false);
        await hub.JoinSession(sessionId);

        // Act
        await hub.OnAuthenticationRefreshedAsync();

        // Assert
        groups.Verify(g => g.RemoveFromGroupAsync(connectionId, sessionId.ToString(), It.IsAny<CancellationToken>()), Times.Once);
        callerProxy.Verify(
            p => p.SendCoreAsync("AccessRevoked", It.Is<object?[]>(a => a.Length == 1 && (string?)a[0] == sessionId.ToString()), It.IsAny<CancellationToken>()),
            Times.Once);
        PresenceHub.ConnectionsOf<PlanningPokerHub>(TestUserId).Should().NotContain((connectionId, sessionId.ToString(), true));
    }

    [Fact]
    public async Task OnAuthenticationRefreshedAsync_OneSessionCheckFails_KeepsThatSessionAndStillChecksTheOther()
    {
        // Arrange
        var failingSessionId = Guid.NewGuid();
        var revokedSessionId = Guid.NewGuid();
        var connectionId = Guid.NewGuid().ToString();
        var refreshing = false;
        var access = new Mock<IPokerSessionAccess>();
        access
            .Setup(a => a.CanUserAccess(failingSessionId, It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(() => refreshing ? Task.FromException<bool>(new TimeoutException()) : Task.FromResult(true));
        access
            .Setup(a => a.CanUserAccess(revokedSessionId, It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => !refreshing);
        var user = Principal((ClaimTypes.NameIdentifier, TestUserId), (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, groups) = BuildHub(user, connectionId, access: access);
        await hub.JoinSession(failingSessionId);
        await hub.JoinSession(revokedSessionId);
        refreshing = true;

        // Act
        await hub.OnAuthenticationRefreshedAsync();

        // Assert
        access.Verify(a => a.CanUserAccess(revokedSessionId, TestUserId, It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
        groups.Verify(g => g.RemoveFromGroupAsync(connectionId, failingSessionId.ToString(), It.IsAny<CancellationToken>()), Times.Never);
        groups.Verify(g => g.RemoveFromGroupAsync(connectionId, revokedSessionId.ToString(), It.IsAny<CancellationToken>()), Times.Once);
        callerProxy.Verify(
            p => p.SendCoreAsync("AccessRevoked", It.Is<object?[]>(a => a.Length == 1 && (string?)a[0] == revokedSessionId.ToString()), It.IsAny<CancellationToken>()),
            Times.Once);
        PresenceHub.ConnectionsOf<PlanningPokerHub>(TestUserId).Should().Contain((connectionId, failingSessionId.ToString(), true))
            .And.NotContain((connectionId, revokedSessionId.ToString(), true));
    }

    [Fact]
    public async Task OnAuthenticationRefreshedAsync_SessionCheckFailsTwiceInARow_EvictsTheConnection()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var connectionId = Guid.NewGuid().ToString();
        var (hub, callerProxy, groups, _) = await JoinWithRefreshAnswers(sessionId, connectionId, null, null);
        await hub.OnAuthenticationRefreshedAsync();

        // Act
        await hub.OnAuthenticationRefreshedAsync();

        // Assert
        groups.Verify(g => g.RemoveFromGroupAsync(connectionId, sessionId.ToString(), It.IsAny<CancellationToken>()), Times.Once);
        callerProxy.Verify(
            p => p.SendCoreAsync("AccessRevoked", It.Is<object?[]>(a => a.Length == 1 && (string?)a[0] == sessionId.ToString()), It.IsAny<CancellationToken>()),
            Times.Once);
        PresenceHub.ConnectionsOf<PlanningPokerHub>(TestUserId).Should().NotContain((connectionId, sessionId.ToString(), true));
    }

    [Fact]
    public async Task OnAuthenticationRefreshedAsync_SessionCheckFailsAgainAfterASuccess_KeepsTheConnection()
    {
        // Arrange — only consecutive failures count
        var sessionId = Guid.NewGuid();
        var connectionId = Guid.NewGuid().ToString();
        var (hub, callerProxy, groups, _) = await JoinWithRefreshAnswers(sessionId, connectionId, null, true, null);
        await hub.OnAuthenticationRefreshedAsync();
        await hub.OnAuthenticationRefreshedAsync();

        // Act
        await hub.OnAuthenticationRefreshedAsync();

        // Assert
        groups.Verify(g => g.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        callerProxy.Verify(p => p.SendCoreAsync("AccessRevoked", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Never);
        PresenceHub.ConnectionsOf<PlanningPokerHub>(TestUserId).Should().Contain((connectionId, sessionId.ToString(), true));
    }

    /// <summary>
    /// Joins a session that admits the user, then answers each refresh's check in turn: <c>null</c> throws, as a
    /// database fault would.
    /// </summary>
    private static async Task<(PlanningPokerHub Hub, Mock<ISingleClientProxy> CallerProxy, Mock<IGroupManager> Groups, Mock<IPokerSessionAccess> Access)> JoinWithRefreshAnswers(
        Guid sessionId,
        string connectionId,
        params bool?[] refreshAnswers)
    {
        var answers = new Queue<bool?>([true, true, .. refreshAnswers]);
        var access = new Mock<IPokerSessionAccess>();
        access
            .Setup(a => a.CanUserAccess(sessionId, It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(() => answers.Dequeue() is { } admits ? Task.FromResult(admits) : Task.FromException<bool>(new TimeoutException()));
        var user = Principal((ClaimTypes.NameIdentifier, TestUserId), (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, groups) = BuildHub(user, connectionId, access: access);
        await hub.JoinSession(sessionId);
        return (hub, callerProxy, groups, access);
    }

    [Fact]
    public async Task OnAuthenticationRefreshedAsync_ConnectionClosedDuringACheck_RethrowsAndEvictsNothing()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var connectionId = Guid.NewGuid().ToString();
        using var connectionAborted = new CancellationTokenSource();
        var refreshing = false;
        var access = new Mock<IPokerSessionAccess>();
        access
            .Setup(a => a.CanUserAccess(sessionId, It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                if (!refreshing)
                    return Task.FromResult(true);
                connectionAborted.Cancel();
                return Task.FromCanceled<bool>(connectionAborted.Token);
            });
        var user = Principal((ClaimTypes.NameIdentifier, TestUserId), (ClaimTypes.Email, TestEmail));
        var (hub, callerProxy, groups) = BuildHub(user, connectionId, access: access, connectionAborted: connectionAborted.Token);
        await hub.JoinSession(sessionId);
        refreshing = true;

        // Act
        var act = () => hub.OnAuthenticationRefreshedAsync();

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        groups.Verify(g => g.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        callerProxy.Verify(p => p.SendCoreAsync("AccessRevoked", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OnDisconnectedAsync_AfterLeavingAnEarlierSession_ReleasesTheSessionStillJoined()
    {
        // Arrange — one connection in two sessions; leaving the first must not lose track of the second.
        var firstSessionId = Guid.NewGuid();
        var secondSessionId = Guid.NewGuid();
        var connectionId = Guid.NewGuid().ToString();
        var user = Principal((ClaimTypes.NameIdentifier, TestUserId), (ClaimTypes.Email, TestEmail));
        var (hub, _, _) = BuildHub(user, connectionId);
        await hub.JoinSession(firstSessionId);
        await hub.JoinSession(secondSessionId);
        await hub.LeaveSession(firstSessionId);

        // Act
        await hub.OnDisconnectedAsync(null);

        // Assert
        PresenceHub.ConnectionsOf<PlanningPokerHub>(TestUserId).Should().NotContain(c => c.ConnectionId == connectionId);
    }

    /// <summary>A token is asked about without its user's elevation, on joining and on every refresh.</summary>
    [Theory]
    [InlineData(null, true)]
    [InlineData(TokenScopes.Write, false)]
    public async Task JoinSession_AndRefresh_CountTheUsersElevationOnlyForASignIn(string? scope, bool expected)
    {
        // Arrange
        var user = scope is null
            ? Principal((ClaimTypes.NameIdentifier, TestUserId), (ClaimTypes.Email, TestEmail))
            : Principal((ClaimTypes.NameIdentifier, TestUserId), (ClaimTypes.Email, TestEmail), (TokenScopes.ClaimType, scope));
        var asked = new List<bool>();
        var access = new Mock<IPokerSessionAccess>();
        access
            .Setup(a => a.CanUserAccess(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback((Guid _, string _, bool mayBeElevated, CancellationToken _) => asked.Add(mayBeElevated))
            .ReturnsAsync(true);
        var hub = BuildHub(user, access: access).Hub;

        // Act
        await hub.JoinSession(Guid.NewGuid());
        await hub.OnAuthenticationRefreshedAsync();

        // Assert
        asked.Should().HaveCount(3).And.AllBeEquivalentTo(expected);
    }
}
