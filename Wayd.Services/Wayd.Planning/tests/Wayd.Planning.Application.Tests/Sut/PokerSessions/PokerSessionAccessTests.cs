using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Exceptions;
using Wayd.Common.Application.Identity.Users;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Application.Requests.Planning;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Planning.Application.PokerSessions;
using Wayd.Planning.Application.Tests.Infrastructure;
using Wayd.Planning.Domain.Models.PlanningPoker;
using Wayd.Planning.Domain.Tests.Data;
using Wayd.Tests.Shared;

namespace Wayd.Planning.Application.Tests.Sut.PokerSessions;

/// <summary>
/// Covers how the caller, or a user by id, is resolved into what a poker session decides access with.
/// </summary>
public class PokerSessionAccessTests : IDisposable
{
    private const string UserId = "user-1";
    private static readonly LocalDate Today = new(2026, 1, 15);

    // 16 January in UTC, still Today in the system zone: membership is read on the system zone's day.
    private static readonly Instant Now = Instant.FromUtc(2026, 1, 16, 5, 0);

    private readonly FakePlanningDbContext _dbContext = new();
    private readonly Mock<ICurrentPrincipal> _currentPrincipal = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Mock<IUserService> _userService = new();
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly PokerSessionAccess _access;

    private readonly Guid _employeeId = Guid.NewGuid();
    private readonly Guid _teamId = Guid.NewGuid();
    private readonly Guid _deskId = Guid.NewGuid();
    private readonly Mock<IPokerSessionHostAccess> _deskAccess = new();

    public PokerSessionAccessTests()
    {
        var calendar = new TestingSystemCalendar(new TestingDateTimeProvider(new FakeClock(Now)));

        _currentUser.Setup(u => u.GetUserId()).Returns(UserId);
        _currentPrincipal.Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>())).ReturnsAsync(_employeeId);
        _userService.Setup(u => u.GetEmployeeIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(_employeeId);
        _userService.Setup(u => u.HasPermissionAsync(UserId, PokerSessionAccess.ViewPermission, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _dispatcher
            .Setup(d => d.Send(It.IsAny<GetTeamsWithMemberQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        _deskAccess.Setup(a => a.Kind).Returns(PokerSessionHostKind.IntakeDesk);
        _deskAccess.Setup(a => a.HostsManagedBy(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new HashSet<Guid>());

        _access = new PokerSessionAccess(_dbContext, _currentPrincipal.Object, _currentUser.Object, _userService.Object, _dispatcher.Object, calendar,
            [_deskAccess.Object]);
    }

    private void MemberOfTeam(Guid teamId) =>
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamsWithMemberQuery>(q => q.EmployeeId == _employeeId && q.AsOf == Today && q.TeamIds.Contains(teamId)), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid> { teamId });

    private PokerSession AddPrivateSession(Action<PokerSessionFaker>? configure = null)
    {
        var faker = new PokerSessionFaker().WithVisibility(Visibility.Private);
        configure?.Invoke(faker);
        var session = faker.Generate();
        _dbContext.AddPokerSession(session);
        return session;
    }

    [Fact]
    public async Task ResolveActor_ShouldCarryTheEmployeeUserAdministratorAndInvitedTeams()
    {
        // Arrange
        var session = AddPrivateSession(f => f.WithInvitedTeams(_teamId, Guid.NewGuid()));
        MemberOfTeam(_teamId);
        _currentPrincipal.Setup(p => p.HasPermission(PokerSessionAccess.AdministratorPermission, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var actor = await _access.ResolveActor(session, TestContext.Current.CancellationToken);

        // Assert
        actor.EmployeeId.Should().Be(_employeeId);
        actor.UserId.Should().Be(UserId);
        actor.IsAdministrator.Should().BeTrue();
        actor.TeamIds.Should().Equal(_teamId);
    }

    [Fact]
    public async Task ResolveActor_SessionWithoutTeamInvites_ShouldNotAskTheOrganization()
    {
        // Arrange
        var session = AddPrivateSession();

        // Act
        var actor = await _access.ResolveActor(session, TestContext.Current.CancellationToken);

        // Assert
        actor.TeamIds.Should().BeEmpty();
        _dispatcher.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ResolveActor_WithoutAnEmployee_ShouldRefuse()
    {
        // Arrange
        var session = AddPrivateSession();
        _currentPrincipal.Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>())).ReturnsAsync((Guid?)null);

        // Act
        var act = () => _access.ResolveActor(session, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task ResolveReader_ShouldResolveTeamsAmongThoseInvitedToPrivateSessions()
    {
        // Arrange
        AddPrivateSession(f => f.WithInvitedTeams(_teamId));
        _dbContext.AddPokerSession(new PokerSessionFaker().WithInvitedTeams(Guid.NewGuid()).Generate());
        MemberOfTeam(_teamId);

        // Act
        var reader = await _access.ResolveReader(TestContext.Current.CancellationToken);

        // Assert
        reader.EmployeeId.Should().Be(_employeeId);
        reader.TeamIds.Should().Equal(_teamId);
        _dispatcher.Verify(d => d.Send(It.Is<GetTeamsWithMemberQuery>(q => q.TeamIds.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CanUserAccess_WithoutViewPermission_ShouldBeFalse()
    {
        // Arrange
        var session = new PokerSessionFaker().Generate();
        _dbContext.AddPokerSession(session);
        _userService.Setup(u => u.HasPermissionAsync(UserId, PokerSessionAccess.ViewPermission, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var canAccess = await _access.CanUserAccess(session.Id, UserId, mayBeElevated: true, TestContext.Current.CancellationToken);

        // Assert
        canAccess.Should().BeFalse();
    }

    [Fact]
    public async Task CanUserAccess_PublicSession_ShouldBeTrue()
    {
        // Arrange
        var session = new PokerSessionFaker().Generate();
        _dbContext.AddPokerSession(session);

        // Act
        var canAccess = await _access.CanUserAccess(session.Id, UserId, mayBeElevated: true, TestContext.Current.CancellationToken);

        // Assert
        canAccess.Should().BeTrue();
    }

    [Fact]
    public async Task CanUserAccess_UnknownSession_ShouldBeFalse()
    {
        // Act
        var canAccess = await _access.CanUserAccess(Guid.NewGuid(), UserId, mayBeElevated: true, TestContext.Current.CancellationToken);

        // Assert
        canAccess.Should().BeFalse();
    }

    [Fact]
    public async Task CanUserAccess_PrivateSession_ShouldAdmitInviteesTeamMembersAndAdministratorsOnly()
    {
        // Arrange
        var invited = AddPrivateSession(f => f.WithInvitedEmployees(_employeeId));
        var throughTeam = AddPrivateSession(f => f.WithInvitedTeams(_teamId));
        var closed = AddPrivateSession(f => f.WithInvitedTeams(Guid.NewGuid()));
        MemberOfTeam(_teamId);
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act & Assert
        (await _access.CanUserAccess(invited.Id, UserId, mayBeElevated: true, cancellationToken)).Should().BeTrue();
        (await _access.CanUserAccess(throughTeam.Id, UserId, mayBeElevated: true, cancellationToken)).Should().BeTrue();
        (await _access.CanUserAccess(closed.Id, UserId, mayBeElevated: true, cancellationToken)).Should().BeFalse();

        _userService.Setup(u => u.HasPermissionAsync(UserId, PokerSessionAccess.AdministratorPermission, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        (await _access.CanUserAccess(closed.Id, UserId, mayBeElevated: true, cancellationToken)).Should().BeTrue();
        (await _access.CanUserAccess(closed.Id, UserId, mayBeElevated: false, cancellationToken)).Should().BeFalse("a token never gets what elevation shows");
    }

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, true)]
    [InlineData(true, true, true, false)]
    public void Reader_CanManage_ShouldAdmitFacilitatorsAndAdministratorsUnlessReadOnly(bool isFacilitator, bool isAdministrator, bool isReadOnly, bool expected)
    {
        // Arrange
        var reader = new PokerSessionReader(_employeeId, isAdministrator, [], isReadOnly);
        Guid[] facilitatorIds = isFacilitator ? [_employeeId] : [Guid.NewGuid()];

        // Act
        var canManage = reader.CanManage(facilitatorIds, hostId: null);

        // Assert
        canManage.Should().Be(expected);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Reader_CanManage_HostManager_ShouldRunTheHostsSessionsUnlessReadOnly(bool isReadOnly, bool expected)
    {
        // Arrange
        var reader = new PokerSessionReader(_employeeId, false, [], isReadOnly, [_deskId]);

        // Act
        var canManage = reader.CanManage([Guid.NewGuid()], _deskId);

        // Assert
        canManage.Should().Be(expected);
        reader.CanManage([Guid.NewGuid()], Guid.NewGuid()).Should().BeFalse();
    }

    private void ManagesDesk() =>
        _deskAccess.Setup(a => a.HostsManagedBy(_employeeId, It.IsAny<CancellationToken>())).ReturnsAsync(new HashSet<Guid> { _deskId });

    [Fact]
    public async Task ResolveActor_DeskAgentOnAHostedSession_ShouldManageItsHost()
    {
        // Arrange
        var session = AddPrivateSession(f => f.WithDeskHost(_deskId));
        ManagesDesk();

        // Act
        var actor = await _access.ResolveActor(session, TestContext.Current.CancellationToken);

        // Assert
        actor.ManagesHost.Should().BeTrue();
        session.CanManage(actor).Should().BeTrue();
    }

    [Fact]
    public async Task ResolveActor_SomeoneOffTheDesk_ShouldNotManageItsHost()
    {
        // Arrange
        var session = AddPrivateSession(f => f.WithDeskHost(_deskId));

        // Act
        var actor = await _access.ResolveActor(session, TestContext.Current.CancellationToken);

        // Assert
        actor.ManagesHost.Should().BeFalse();
        session.CanAccess(actor).Should().BeFalse();
    }

    [Fact]
    public async Task ResolveActor_StandaloneSession_ShouldNotAskAnyHost()
    {
        // Arrange
        var session = AddPrivateSession();
        ManagesDesk();

        // Act
        var actor = await _access.ResolveActor(session, TestContext.Current.CancellationToken);

        // Assert
        actor.ManagesHost.Should().BeFalse();
        _deskAccess.Verify(a => a.HostsManagedBy(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ResolveReader_ShouldCarryTheHostsTheReaderManages()
    {
        // Arrange
        ManagesDesk();
        var hosted = AddPrivateSession(f => f.WithDeskHost(_deskId).WithFacilitators(Guid.NewGuid()));
        var otherDesk = AddPrivateSession(f => f.WithDeskHost(Guid.NewGuid()).WithFacilitators(Guid.NewGuid()));

        // Act
        var reader = await _access.ResolveReader(TestContext.Current.CancellationToken);

        // Assert
        reader.ManagedHostIds.Should().Equal(_deskId);
        var filter = reader.Filter.Compile();
        filter(hosted).Should().BeTrue();
        filter(otherDesk).Should().BeFalse();
    }

    [Fact]
    public async Task CanUserAccess_HostedSession_ShouldAdmitWhoeverManagesItsHost()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var hosted = AddPrivateSession(f => f.WithDeskHost(_deskId).WithFacilitators(Guid.NewGuid()));

        // Act & Assert
        (await _access.CanUserAccess(hosted.Id, UserId, mayBeElevated: true, cancellationToken)).Should().BeFalse();

        ManagesDesk();
        (await _access.CanUserAccess(hosted.Id, UserId, mayBeElevated: true, cancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task CanUserAccess_HostedSession_OffTheDeskButInvited_ShouldStillAdmit()
    {
        // Arrange — leaving a desk rechecks the session in full, so an invite of its own keeps them connected.
        var session = AddPrivateSession(f => f.WithDeskHost(_deskId).WithFacilitators(Guid.NewGuid()).WithInvitedEmployees(_employeeId));

        // Act
        var canAccess = await _access.CanUserAccess(session.Id, UserId, mayBeElevated: true, TestContext.Current.CancellationToken);

        // Assert
        canAccess.Should().BeTrue();
    }

    [Fact]
    public async Task CanUserAccess_HostedSession_OffTheDeskButAFacilitator_ShouldStillAdmit()
    {
        // Arrange — whoever started a desk's session is stored as one of its facilitators, and stays one.
        var session = AddPrivateSession(f => f.WithDeskHost(_deskId).WithFacilitators(_employeeId));

        // Act
        var canAccess = await _access.CanUserAccess(session.Id, UserId, mayBeElevated: true, TestContext.Current.CancellationToken);

        // Assert
        canAccess.Should().BeTrue();
    }

    [Fact]
    public async Task ManagesHost_KindNoModuleAnswersFor_ShouldBeFalse()
    {
        // Arrange
        var access = new PokerSessionAccess(_dbContext, _currentPrincipal.Object, _currentUser.Object, _userService.Object, _dispatcher.Object,
            Mock.Of<ISystemCalendar>(), []);

        // Act
        var managesHost = await access.ManagesHost(new PokerSessionHost(PokerSessionHostKind.IntakeDesk, _deskId), _employeeId,
            TestContext.Current.CancellationToken);

        // Assert
        managesHost.Should().BeFalse();
    }

    [Fact]
    public void Reader_CanManage_AdministratorWithNoEmployee_ShouldBeFalse()
    {
        // Arrange — every poker command needs a linked employee, so offering the controls would only fail.
        var reader = new PokerSessionReader(null, true, [], false);

        // Act
        var canManage = reader.CanManage([Guid.NewGuid()], hostId: null);

        // Assert
        canManage.Should().BeFalse();
    }

    public void Dispose() => _dbContext.Dispose();
}
