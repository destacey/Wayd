namespace Wayd.Web.Api.Models.Admin.Messaging;

/// <summary>
/// Identifies the dead-lettered messages a replay or discard operation targets.
/// </summary>
public class DeadLetterMessagesRequest
{
    /// <summary>Ids of the dead-lettered messages to act on; at least one is required.</summary>
    public List<Guid> Ids { get; set; } = [];
}
