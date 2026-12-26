using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Wayd.Infrastructure.Auth;

namespace Wayd.Infrastructure.SignalR;

/// <summary>
/// A hub that tracks who is present in a group, keyed by user so one person open in several tabs
/// counts once.
/// </summary>
/// <remarks>
/// Derived hubs (planning poker, story maps) decide who may join and what a group key means, and
/// inherit the bookkeeping, so the participant shape is defined once.
/// <para>
/// Presence is in-memory and per-instance. It is a live view of who is connected here, not a
/// record — a scaled-out deployment needs a backplane for it to be complete.
/// </para>
/// </remarks>
public abstract class PresenceHub(ILogger logger) : Hub
{
    private readonly ILogger _logger = logger;

    // Qualified by hub type: the dictionaries are static and shared by every derived hub, so an
    // unqualified key would let a poker session and a story map with the same Guid collide, and
    // would let one hub's disconnect evict the other's presence.
    // qualifiedKey → (userId → PresenceEntry)
    private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, PresenceEntry>> _groups = new();

    // connectionId → the qualifiedKey it last joined, which leaveOtherGroups moves it out of
    private static readonly ConcurrentDictionary<string, string> _connections = new();

    private string Qualify(string groupKey) => $"{GetType().Name}:{groupKey}";

    // SignalR groups are named with the raw key, so broadcasts strip the qualifier back off.
    private static string Unqualify(string presenceKey) =>
        presenceKey[(presenceKey.IndexOf(':') + 1)..];

    /// <summary>
    /// Adds the caller to a group and announces their presence.
    /// </summary>
    /// <remarks>
    /// Callers are expected to have authorized the join already — this does not check, because what
    /// counts as permission differs per hub (a permission claim, a feature flag, or both).
    /// </remarks>
    /// <param name="groupKey">Identifies the group; opaque to presence.</param>
    /// <param name="leaveOtherGroups">
    /// Moves the connection out of any group it is already in. Set where one connection may only be
    /// in one group at a time; without it a stale entry is left behind on the previous group.
    /// </param>
    protected async Task JoinPresenceGroup(
        string groupKey,
        bool leaveOtherGroups = false)
    {
        var connectionId = Context.ConnectionId;
        var presenceKey = Qualify(groupKey);

        if (leaveOtherGroups
            && _connections.TryGetValue(connectionId, out var existingKey)
            && existingKey != presenceKey)
        {
            await Groups.RemoveFromGroupAsync(connectionId, Unqualify(existingKey));
            await RemovePresence(connectionId, existingKey);
        }

        var userId = Context.User?.GetUserId();
        // Fall back to email: GetComposedName returns null when there is no first-name claim.
        var name = FirstNonBlank(
            Context.User.GetComposedName(),
            Context.User?.GetEmail());
        // Nullable: an account need not be linked to an employee. Clients use it to open the
        // person's employee record, and omit that affordance when it is absent.
        var employeeId = Context.User?.GetEmployeeId();

        // Refused the group, not merely the roster: group membership is what delivers a record's
        // content, and a participant nobody else can see is its own problem in a live session.
        // Reachable only for an authenticated account with no name and no email.
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(name))
            return;

        await Groups.AddToGroupAsync(connectionId, groupKey);

        // A failed re-check from an earlier stay in this group must not count against a join that was just allowed.
        Context.Items.Remove(RecheckFailedKey(presenceKey));
        _connections[connectionId] = presenceKey;

        var participants = _groups.GetOrAdd(presenceKey, _ => new ConcurrentDictionary<string, PresenceEntry>());

        var mayBeElevated = TokenScopeAccess.MayBeElevated(Context.User);
        var isNewParticipant = false;
        participants.AddOrUpdate(
            userId,
            _ =>
            {
                isNewParticipant = true;
                var entry = new PresenceEntry(userId, name, employeeId);
                lock (entry.Connections)
                {
                    entry.Connections[connectionId] = mayBeElevated;
                }
                return entry;
            },
            (_, existing) =>
            {
                lock (existing.Connections)
                {
                    // Count zero means the entry is being reused after its last connection went
                    // away but before it was removed, so this is a fresh arrival.
                    if (existing.Connections.Count == 0)
                        isNewParticipant = true;
                    existing.Connections[connectionId] = mayBeElevated;
                }
                return existing;
            });

        await Clients.Caller.SendAsync(
            "ParticipantList",
            participants.Values
                .Select(e => new { Id = e.UserId, e.Name, e.EmployeeId })
                .ToArray());

        if (isNewParticipant)
        {
            await Clients.OthersInGroup(groupKey).SendAsync(
                "ParticipantJoined",
                new { Id = userId, Name = name, EmployeeId = employeeId });
        }
    }

    /// <summary>Removes the caller from a group and announces their departure.</summary>
    protected async Task LeavePresenceGroup(string groupKey)
    {
        var connectionId = Context.ConnectionId;

        await Groups.RemoveFromGroupAsync(connectionId, groupKey);
        await RemovePresence(connectionId, Qualify(groupKey));
    }

    /// <summary>
    /// The connection options every presence hub is mapped with: a connection's sign-in lapses with the token it
    /// was made with unless the client refreshes it, so a person who can no longer sign in stops receiving
    /// broadcasts within one token lifetime.
    /// </summary>
    /// <remarks>
    /// The client refreshes shortly before the token expires, sending a fresh Wayd JWT. SignalR refuses a refresh
    /// that would change whose connection it is. A connection that is not refreshed is closed when the token
    /// expires; the client reconnects through negotiate and joins again through the hub's checks. A personal
    /// access token is given an expiry on hub requests, one Wayd JWT lifetime away or the token's own if sooner, so
    /// a connection made with one is closed then too, unless the client refreshes it by sending the token again.
    /// </remarks>
    public static void ConfigureConnections(HttpConnectionDispatcherOptions options)
    {
        options.EnableAuthenticationRefresh = true;
        options.CloseOnAuthenticationExpiration = true;
    }

    /// <summary>
    /// Whether the record a group broadcasts still admits the user, asked again each time the connection's
    /// sign-in is refreshed.
    /// </summary>
    protected abstract Task<bool> StillAdmits(Guid recordId, string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Takes the connection out of every group whose record no longer admits its user, as
    /// <see cref="Evict{THub}"/> does.
    /// </summary>
    /// <remarks>
    /// <see cref="RealtimeAccessRevoker"/> evicts on the events that take access away, but only the connections
    /// held by the instance that handles the event. Asking again here reaches every connection, on whichever
    /// instance holds it, within one token lifetime, or two when a check fails once (see <see cref="Admits"/>).
    /// </remarks>
    public override async Task OnAuthenticationRefreshedAsync()
    {
        var connectionId = Context.ConnectionId;
        var userId = Context.User?.GetUserId();

        foreach (var presenceKey in PresenceKeysOf(connectionId))
        {
            var groupKey = Unqualify(presenceKey);
            if (!string.IsNullOrEmpty(userId)
                && Guid.TryParse(groupKey, out var recordId)
                && await Admits(presenceKey, recordId, userId))
            {
                UpdateMayBeElevated(presenceKey, userId, connectionId);
                continue;
            }

            await Groups.RemoveFromGroupAsync(connectionId, groupKey);
            await RemovePresence(connectionId, presenceKey);
            await Clients.Caller.SendAsync("AccessRevoked", groupKey);
        }

        await base.OnAuthenticationRefreshedAsync();
    }

    /// <summary>
    /// The refresh may have replaced a sign-in to the web app with a token, or a token with a sign-in.
    /// </summary>
    private void UpdateMayBeElevated(string presenceKey, string userId, string connectionId)
    {
        if (!_groups.TryGetValue(presenceKey, out var participants) || !participants.TryGetValue(userId, out var entry))
            return;

        lock (entry.Connections)
        {
            if (entry.Connections.ContainsKey(connectionId))
                entry.Connections[connectionId] = TokenScopeAccess.MayBeElevated(Context.User);
        }
    }

    /// <summary>
    /// Whether the record still admits the user, failing open once: a check that fails keeps the connection in the
    /// group until the next refresh, so a transient fault does not close a live session, and a second consecutive
    /// failure for the same group evicts it, so a fault that never clears cannot keep the record's broadcasts
    /// flowing. Failures are not sorted into transient and lasting, because a database fault does not say which it
    /// is. A failure goes no further than its own group unless the connection has closed.
    /// </summary>
    private async Task<bool> Admits(string presenceKey, Guid recordId, string userId)
    {
        var failuresKey = RecheckFailedKey(presenceKey);

        try
        {
            var admits = await StillAdmits(recordId, userId, Context.ConnectionAborted);
            Context.Items.Remove(failuresKey);
            return admits;
        }
        catch (NotFoundException)
        {
            // A deleted user holds nothing.
            return false;
        }
        catch (Exception ex) when (!Context.ConnectionAborted.IsCancellationRequested)
        {
            if (Context.Items.Remove(failuresKey))
            {
                _logger.LogError(ex, "{Hub} could not re-check record {RecordId} for user {UserId} on connection {ConnectionId} twice in a row; evicting the connection from it.", GetType().Name, recordId, userId, Context.ConnectionId);
                return false;
            }

            Context.Items[failuresKey] = true;
            _logger.LogWarning(ex, "{Hub} could not re-check record {RecordId} for user {UserId} on connection {ConnectionId}; it stays in the group until the next refresh, which evicts it if the check fails again.", GetType().Name, recordId, userId, Context.ConnectionId);
            return true;
        }
    }

    /// <summary>
    /// The <see cref="HubCallerContext.Items"/> key marking that the last re-check of a group failed. Kept on the
    /// connection, so it goes when the connection does.
    /// </summary>
    private static string RecheckFailedKey(string presenceKey) => $"{nameof(PresenceHub)}.RecheckFailed:{presenceKey}";

    /// <summary>The groups of this hub the connection is present in.</summary>
    private List<string> PresenceKeysOf(string connectionId)
    {
        var prefix = Qualify(string.Empty);
        var result = new List<string>();

        foreach (var (presenceKey, participants) in _groups)
        {
            if (!presenceKey.StartsWith(prefix, StringComparison.Ordinal))
                continue;

            foreach (var entry in participants.Values)
            {
                lock (entry.Connections)
                {
                    if (!entry.Connections.ContainsKey(connectionId))
                        continue;
                }

                result.Add(presenceKey);
                break;
            }
        }

        return result;
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // Every group, not only the last joined: a connection may be in several.
        foreach (var presenceKey in PresenceKeysOf(Context.ConnectionId))
        {
            await RemovePresence(Context.ConnectionId, presenceKey);
        }

        _connections.TryRemove(Context.ConnectionId, out _);

        await base.OnDisconnectedAsync(exception);
    }

    private async Task RemovePresence(string connectionId, string presenceKey)
    {
        var removedUserId = ReleasePresence(connectionId, presenceKey);

        if (removedUserId is not null)
        {
            await Clients.Group(Unqualify(presenceKey))
                .SendAsync("ParticipantLeft", new { Id = removedUserId });
        }
    }

    /// <summary>
    /// The connections <paramref name="userId"/> has in <typeparamref name="THub"/>'s groups on this instance,
    /// with the group each is in and whether the user's elevation applies to it.
    /// </summary>
    internal static IReadOnlyList<(string ConnectionId, string GroupKey, bool MayBeElevated)> ConnectionsOf<THub>(string userId)
        where THub : PresenceHub
    {
        var prefix = $"{typeof(THub).Name}:";
        var result = new List<(string, string, bool)>();

        foreach (var (presenceKey, participants) in _groups)
        {
            if (!presenceKey.StartsWith(prefix, StringComparison.Ordinal)
                || !participants.TryGetValue(userId, out var entry))
                continue;

            lock (entry.Connections)
            {
                result.AddRange(entry.Connections.Select(c => (c.Key, Unqualify(presenceKey), c.Value)));
            }
        }

        return result;
    }

    /// <summary>Every user present in some hub's group on this instance.</summary>
    internal static IReadOnlySet<string> PresentUsers() =>
        _groups.Values.SelectMany(participants => participants.Keys).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The users present in one of <typeparamref name="THub"/>'s groups on this instance, with their connections there. A user
    /// with both sign-ins and tokens connected is returned once for each, since their elevation applies only to the
    /// first.
    /// </summary>
    internal static IReadOnlyList<(string UserId, bool MayBeElevated, IReadOnlyList<string> ConnectionIds)> PresentIn<THub>(string groupKey)
        where THub : PresenceHub
    {
        if (!_groups.TryGetValue($"{typeof(THub).Name}:{groupKey}", out var participants))
            return [];

        var result = new List<(string, bool, IReadOnlyList<string>)>();
        foreach (var (userId, entry) in participants)
        {
            lock (entry.Connections)
            {
                foreach (var connections in entry.Connections.GroupBy(c => c.Value, c => c.Key))
                    result.Add((userId, connections.Key, [.. connections]));
            }
        }

        return result;
    }

    /// <summary>
    /// Removes a connection from a group from outside the hub, for a caller that is no longer allowed in it:
    /// its group membership and presence go, the group is told it left, and the connection is sent
    /// <c>AccessRevoked</c> so the client can stop it. The server cannot close a connection from outside the
    /// hub, but out of the group it receives nothing more.
    /// </summary>
    internal static async Task Evict<THub>(IHubContext<THub> hubContext, string connectionId, string groupKey)
        where THub : PresenceHub
    {
        await hubContext.Groups.RemoveFromGroupAsync(connectionId, groupKey);

        var removedUserId = ReleasePresence(connectionId, $"{typeof(THub).Name}:{groupKey}");
        if (removedUserId is not null)
        {
            await hubContext.Clients.Group(groupKey)
                .SendAsync("ParticipantLeft", new { Id = removedUserId });
        }

        await hubContext.Clients.Client(connectionId).SendAsync("AccessRevoked", groupKey);
    }

    /// <summary>
    /// Drops a connection from a group's presence, returning the user who left it when that was their last
    /// connection there.
    /// </summary>
    private static string? ReleasePresence(string connectionId, string presenceKey)
    {
        _connections.TryRemove(connectionId, out _);

        if (!_groups.TryGetValue(presenceKey, out var participants))
            return null;

        string? removedUserId = null;

        foreach (var (userId, entry) in participants)
        {
            bool shouldRemove;
            lock (entry.Connections)
            {
                if (!entry.Connections.Remove(connectionId))
                    continue;

                // Only when the last tab closes — a user open twice stays present.
                shouldRemove = entry.Connections.Count == 0;
            }

            if (shouldRemove)
            {
                participants.TryRemove(userId, out _);
                removedUserId = userId;
            }

            break;
        }

        return removedUserId;
    }

    private static string? FirstNonBlank(params string?[] values)
    {
        foreach (var v in values)
        {
            if (!string.IsNullOrWhiteSpace(v)) return v;
        }
        return null;
    }

    private record PresenceEntry(string UserId, string Name, string? EmployeeId)
    {
        /// <summary>Each connection's id, and whether the user's elevation applies to it.</summary>
        public Dictionary<string, bool> Connections { get; } = [];
    }
}
