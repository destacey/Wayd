using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Validators;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Application.Requests.WorkManagement.Commands;

/// <summary>
/// Creates or updates a managed workspace's work items from one sync of the outside system, resolving each
/// item's people, team and iteration to their Wayd counterparts.
/// </summary>
/// <param name="ConnectionId">The connection whose sync produced these items. Scopes external identity mappings.</param>
/// <param name="Connector">The external system these items came from.</param>
/// <param name="WorkspaceId">The Wayd workspace the items belong to.</param>
/// <param name="WorkItemBatches">
/// The items as the outside system reports them, a batch at a time. The handler gathers them into batches of a fixed
/// size and saves each before reading on, so it holds one batch, not the whole workspace. Enumerated once, in
/// process: the command is sent, never queued or serialized.
/// </param>
/// <param name="TeamMappings">External team id to Wayd team id; a null value leaves the item without a team.</param>
/// <param name="IterationMappings">External iteration id to Wayd iteration id.</param>
/// <remarks>
/// An item that cannot be saved, such as one whose state is in no workflow its type follows, is skipped and logged
/// rather than failing the rest; the result says how far back the oldest of them reaches. So is an item that fails
/// <see cref="IExternalWorkItemValidator"/>, which is checked as its batch arrives.
/// </remarks>
public sealed record SyncExternalWorkItemsCommand(Guid ConnectionId, Connector Connector, Guid WorkspaceId, IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> WorkItemBatches, Dictionary<Guid, Guid?> TeamMappings, Dictionary<string, Guid> IterationMappings) : ICommand<ExternalWorkItemsSynced>, ILongRunningRequest;

/// <summary>What a <see cref="SyncExternalWorkItemsCommand"/> read, and what it left unsaved.</summary>
/// <param name="Read">How many items the batches held, saved or not.</param>
/// <param name="NewestRead">The newest change among the items read; null when there were none.</param>
/// <param name="OldestNotSaved">
/// The oldest change among the items it skipped; null when it saved every item. A sync must read from before it
/// again, or the skipped item stays as it was until it next changes.
/// </param>
public sealed record ExternalWorkItemsSynced(int Read, Instant? NewestRead, Instant? OldestNotSaved);

public sealed class SyncExternalWorkItemsCommandValidator : CustomValidator<SyncExternalWorkItemsCommand>
{
    public SyncExternalWorkItemsCommandValidator()
    {
        RuleFor(c => c.ConnectionId)
            .NotEmpty();

        RuleFor(c => c.WorkspaceId)
            .NotEmpty();

        RuleFor(c => c.WorkItemBatches)
            .NotNull();

        RuleFor(c => c.TeamMappings)
            .NotNull();

        When(c => c.TeamMappings.Count > 0, () =>
        {
            RuleForEach(c => c.TeamMappings).ChildRules(teamMapping =>
            {
                teamMapping.RuleFor(tm => tm.Key)
                    .NotEmpty();

                teamMapping.When(tm => tm.Value.HasValue, () =>
                {
                    teamMapping.RuleFor(tm => tm.Value)
                        .NotEmpty()
                        .Must(v => v.HasValue && v.Value != Guid.Empty);
                });
            });
        });

        RuleFor(c => c.IterationMappings)
            .NotNull();

        When(c => c.IterationMappings.Count > 0, () =>
        {
            RuleForEach(c => c.IterationMappings).ChildRules(iterationMapping =>
            {
                iterationMapping.RuleFor(tm => tm.Key)
                    .NotEmpty();

                iterationMapping.RuleFor(tm => tm.Value)
                    .NotEmpty();
            });
        });
    }
}
