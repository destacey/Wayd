using Wayd.Common.Application.Validators;

namespace Wayd.Common.Application.Requests.WorkManagement.Commands;

/// <summary>
/// Records that a managed workspace's item sync completed every step, so its next differential sync reads only
/// what changed after <paramref name="SyncedThrough"/>.
/// </summary>
/// <param name="WorkspaceId">The workspace.</param>
/// <param name="SyncedThrough">The newest change the source reported among the items the sync read.</param>
public sealed record RecordWorkItemsSyncedCommand(Guid WorkspaceId, Instant SyncedThrough) : ICommand;

/// <summary>Requires the workspace.</summary>
public sealed class RecordWorkItemsSyncedCommandValidator : CustomValidator<RecordWorkItemsSyncedCommand>
{
    public RecordWorkItemsSyncedCommandValidator()
    {
        RuleFor(c => c.WorkspaceId)
            .NotEmpty();
    }
}
