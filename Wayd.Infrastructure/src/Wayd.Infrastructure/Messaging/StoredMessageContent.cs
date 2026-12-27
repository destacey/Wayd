using System.Text.Json;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events.Discussions;
using Wayd.Common.Domain.Events.StatusWorkflows;
using Wayd.DemandManagement.Domain;
using Wolverine.Util;

namespace Wayd.Infrastructure.Messaging;

/// <summary>
/// Which stored messages can name a private record. Whoever looks after message delivery reads what failed, so their
/// content needs the same admin access as the records they are about.
/// </summary>
/// <remarks>
/// Decided by the event's namespace, so an event added to one of these areas is covered without being listed. An
/// event every module shares is decided by the record its body names.
/// </remarks>
public static class StoredMessageContent
{
    private static readonly (string Namespace, ElevationArea Area)[] _privateRecordEvents =
    [
        ("Wayd.Common.Domain.Events.DemandManagement.", ElevationArea.DemandManagement),
        ("Wayd.Common.Domain.Events.Planning.Roadmaps.", ElevationArea.Roadmaps),
    ];

    /// <summary>The shared events, each with the member of its body that says what kind of record it is about.</summary>
    private static readonly Dictionary<string, string> _sharedEvents = new()
    {
        [typeof(DiscussionMessagePostedEvent).ToMessageTypeName()] = nameof(DiscussionMessagePostedEvent.ChannelType),
        [typeof(StatusWorkflowSwitchedEvent).ToMessageTypeName()] = nameof(StatusWorkflowSwitchedEvent.OwnerType),
    };

    private static readonly string[] _intakeRequestKeys =
    [
        DemandManagementDiscussionChannels.IntakeRequest.Key,
        DemandManagementWorkflowOwners.IntakeRequest.Key,
    ];

    /// <summary>
    /// The area that must be elevated to read the content of a message of <paramref name="messageType"/>, or null
    /// when it names no private record. A shared event whose <paramref name="body"/> does not say what it is about
    /// counts as private.
    /// </summary>
    public static ElevationArea? AreaOf(string? messageType, byte[]? body)
    {
        if (messageType is null)
            return null;

        foreach (var (prefix, area) in _privateRecordEvents)
        {
            if (messageType.StartsWith(prefix, StringComparison.Ordinal))
                return area;
        }

        if (!_sharedEvents.TryGetValue(messageType, out var member))
            return null;

        var recordType = TextOf(body, member);
        return recordType is null || _intakeRequestKeys.Contains(recordType) ? ElevationArea.DemandManagement : null;
    }

    private static string? TextOf(byte[]? body, string member)
    {
        try
        {
            using var json = JsonDocument.Parse(body ?? []);
            if (json.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            // The casing is the message serializer's choice.
            var value = json.RootElement.EnumerateObject()
                .FirstOrDefault(p => p.Name.Equals(member, StringComparison.OrdinalIgnoreCase)).Value;
            return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
