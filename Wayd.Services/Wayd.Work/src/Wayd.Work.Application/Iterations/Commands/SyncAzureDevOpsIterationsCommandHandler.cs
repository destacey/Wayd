using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Links;
using Wayd.Common.Application.Models;
using Wayd.Work.Domain;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Events.Planning.Iterations;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Models.Planning.Iterations;
using Wayd.Work.Domain.Models;
using Wayd.Common.Domain.Events;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.Iterations.Commands;

public sealed class SyncAzureDevOpsIterationsCommandHandler(IWorkDbContext workDbContext, ILogger<SyncAzureDevOpsIterationsCommandHandler> logger, IDateTimeProvider dateTimeProvider, ILinkWriter linkWriter)
 : ICommandHandler<SyncAzureDevOpsIterationsCommand>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly ILogger<SyncAzureDevOpsIterationsCommandHandler> _logger = logger;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILinkWriter _linkWriter = linkWriter;

    public async Task<Result> Handle(SyncAzureDevOpsIterationsCommand request, CancellationToken cancellationToken)
    {
        if (request.Iterations.Count == 0)
        {
            _logger.LogInformation("No iterations to sync for SystemId {SystemId}.", request.SystemId);
            return Result.Success();
        }

        var syncLog = new IterationSyncLog(request.Iterations.Count);

        // Group incoming iterations by ProjectId and process each project separately (chunked)
        var groups = request.Iterations.GroupBy(i => i.Metadata.ProjectId);

        foreach (var group in groups)
        {
            var azdoProjectId = group.Key;

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Processing {IterationCount} iterations for SystemId {SystemId} and Azdo Project {AzdoProjectId}", group.Count(), request.SystemId, azdoProjectId);
            }

            var projectIterations = await _workDbContext.Iterations
            .Include(i => i.ExternalMetadata)
            .Where(i => i.OwnershipInfo.SystemId == request.SystemId
            && i.ExternalMetadata.Any(em => em.Name == IterationMetadataNames.ProjectId && em.Value == azdoProjectId.ToString()))
            .ToListAsync(cancellationToken);

            // Delete iterations that are no longer present for this project.
            var externalIdsToKeep = group.Select(i => i.Id.ToString()).ToHashSet(StringComparer.Ordinal);
            await DeleteMissingIterations(projectIterations, externalIdsToKeep, syncLog, cancellationToken);

            var processResult = await ProcessIterations(request.SystemId, group, azdoProjectId, projectIterations, request.TeamMappings, syncLog, cancellationToken);
            if (processResult.IsFailure)
            {
                return PublishSyncLog(processResult, request.SystemId, azdoProjectId, syncLog);
            }
        }

        // All groups processed successfully
        return PublishSyncLog(Result.Success(), request.SystemId, null, syncLog);

        Result PublishSyncLog(Result result, string systemId, Guid? azdoProjectId, IterationSyncLog log)
        {
            _logger.LogInformation("Synced {Processed} external iterations for system {SystemId}{AzdoProjectPart}. Requested: {Requested}, Created: {Created}, Updated: {Updated}, Deleted: {Deleted}, Last External Id: {LastExternalId}.",
            log.Processed,
            systemId,
            azdoProjectId.HasValue ? $" and Azdo Project {azdoProjectId}" : string.Empty,
            log.Requested,
            log.Created,
            log.Updated,
            log.Deleted,
            log.LastExternalId);

            return result;
        }
    }

    /// <summary>
    /// Deletes iterations that exist in the local database but are no longer present in the external system
    /// for the current project group.
    /// </summary>
    private async Task DeleteMissingIterations(List<Iteration> projectIterations, HashSet<string> externalIdsToKeep, IterationSyncLog syncLog, CancellationToken cancellationToken)
    {
        if (projectIterations.Count == 0)
            return;

        // A released iteration belongs to Wayd's users now, so the source no longer listing it removes nothing.
        var iterationsToDelete = projectIterations
        .Where(pi => pi.OwnershipInfo.Ownership == Ownership.Managed
            && pi.OwnershipInfo.ExternalId != null
            && !externalIdsToKeep.Contains(pi.OwnershipInfo.ExternalId))
        .ToList();

        if (iterationsToDelete.Count == 0)
            return;

        var timestamp = _dateTimeProvider.Now;
        var actor = EventActor.Sync(null);
        foreach (var iteration in iterationsToDelete)
        {
            iteration.Delete(actor, timestamp);

            // A link has no foreign key to its record, so it would outlive the sprint.
            if (iteration.Type == IterationType.Sprint)
                await _linkWriter.RemoveAll(WorkLinkOwners.Sprint.Key, iteration.Id, actor, cancellationToken);
        }

        _workDbContext.Iterations.RemoveRange(iterationsToDelete);

        // One transaction, so a delete that fails leaves the history still pointing at the
        // iterations it kept.
        await using var unitOfWork = await _workDbContext.BeginUnitOfWork(cancellationToken);

        // The database cannot clear these itself (see WorkItemStateHistoryConfig). The history
        // keeps the source's iteration id, so a period still says which iteration it was in.
        var deletedIds = iterationsToDelete.Select(i => i.Id).ToArray();
        await _workDbContext.WorkItemStateHistory
            .Where(h => h.IterationId != null && deletedIds.Contains(h.IterationId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.IterationId, (Guid?)null), cancellationToken);

        await _workDbContext.SaveChangesAsync(cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
        syncLog.IterationDeleted(iterationsToDelete.Count);
    }

    /// <summary>
    /// Processes the iterations from the provided external iteration group, updating existing iterations or creating new ones as necessary.
    /// </summary>
    private async Task<Result> ProcessIterations(string systemId, IEnumerable<IExternalIteration<AzdoIterationMetadata>> externalIterations, Guid azdoProjectId, List<Iteration> projectIterations, Dictionary<Guid, Guid?> teamMappings, IterationSyncLog syncLog, CancellationToken cancellationToken)
    {
        // Build lookups to avoid O(n^2) FirstOrDefault calls
        var existingByExternalId = projectIterations
        .Where(pi => !string.IsNullOrEmpty(pi.OwnershipInfo.ExternalId))
        .ToDictionary(pi => pi.OwnershipInfo.ExternalId!, StringComparer.Ordinal);

        var teamTypes = await _workDbContext.WorkTeams
            .Select(t => new { t.Id, t.Type })
            .ToDictionaryAsync(t => t.Id, t => t.Type, cancellationToken);

        List<Iteration> movedOpenSprints = [];

        foreach (var externalIteration in externalIterations)
        {
            syncLog.IterationRequested(externalIteration.Id);

            Guid? teamId = null;
            if (externalIteration.TeamId.HasValue)
            {
                teamMappings.TryGetValue(externalIteration.TeamId.Value, out teamId);
            }

            var sprintType = externalIteration.Type;
            if (sprintType == IterationType.Sprint)
            {
                // Validate that the mapped team (if any) supports sprints
                if (teamId.HasValue && teamTypes.TryGetValue(teamId.Value, out var teamType))
                {
                    if (teamType != TeamType.Team)
                    {
                        sprintType = IterationType.Iteration;
                    }
                }
            }

            var externalIdString = externalIteration.Id.ToString();
            if (existingByExternalId.TryGetValue(externalIdString, out var existingIteration))
            {
                // Released with its workspace, which a connection has since adopted: the sync writes it again.
                if (existingIteration.OwnershipInfo.Ownership == Ownership.Owned)
                {
                    var adoptResult = existingIteration.Adopt(
                        new ExternalReference(Connector.AzureDevOps, systemId, externalIdString),
                        EventActor.Sync(null),
                        _dateTimeProvider.Now);
                    if (adoptResult.IsFailure)
                    {
                        _logger.LogError("Failed to adopt iteration {IterationId} for SystemId {SystemId} and Azdo Project {AzdoProjectId}: {Error}", existingIteration.Id, systemId, azdoProjectId, adoptResult.Error);
                        return Result.Failure($"Failed to update iterations for SystemId {systemId} and Azdo Project {azdoProjectId}.");
                    }
                }

                var previousTeamId = existingIteration.TeamId;
                var updateResult = existingIteration.Update(
                    externalIteration.Name,
                    sprintType,
                    IterationDateRange.Create(externalIteration.Start, externalIteration.End),
                    teamId,
                    EventActor.Sync(null),
                    _dateTimeProvider.Now
                );
                if (updateResult.IsFailure)
                {
                    _logger.LogError("Failed to update iteration {IterationName} for SystemId {SystemId} and Azdo Project {AzdoProjectId}: {Error}", externalIteration.Name, systemId, azdoProjectId, updateResult.Error);
                    return Result.Failure($"Failed to update iterations for SystemId {systemId} and Azdo Project {azdoProjectId}.");
                }

                if (existingIteration.TeamId is not null
                    && existingIteration.TeamId != previousTeamId
                    && existingIteration.Started is not null
                    && existingIteration.Completed is null)
                {
                    movedOpenSprints.Add(existingIteration);
                }

                // Update editable external metadata
                existingIteration.ExternalMetadataManager.Upsert("Path", externalIteration.Metadata.Path);
                if (externalIteration.Metadata.TeamName is { } teamName)
                    existingIteration.ExternalMetadataManager.Upsert("Team", teamName);
                else
                    existingIteration.ExternalMetadataManager.Remove("Team");

                syncLog.IterationUpdated();
            }
            else
            {
                var ownershipInfo = OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, systemId, externalIdString);

                List<KeyValueObjectMetadata> externalMetadata =
                [
                    new(Guid.Empty, IterationMetadataNames.ProjectId, azdoProjectId.ToString()),
                    new(Guid.Empty, "Identifier", externalIteration.Metadata.Identifier.ToString()),
                    new(Guid.Empty, "Path", externalIteration.Metadata.Path)
                ];
                if (externalIteration.Metadata.TeamName is { } teamName)
                    externalMetadata.Add(new(Guid.Empty, "Team", teamName));

                var newIteration = Iteration.Create(
                    externalIteration.Name,
                    sprintType,
                    IterationDateRange.Create(externalIteration.Start, externalIteration.End),
                    teamId,
                    ownershipInfo,
                    externalMetadata,
                    EventActor.Sync(null),
                    _dateTimeProvider.Now
                );

                await _workDbContext.Iterations.AddAsync(newIteration, cancellationToken);

                syncLog.IterationCreated();
            }
        }

        await CompleteCollidingOpenSprints(movedOpenSprints, cancellationToken);

        // Persist changes for this project group (creates/updates)
        await _workDbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <summary>
    /// A team has one open sprint, so an open sprint the source moved to a team that already has one is
    /// completed now; the team's own sprint stays open. Without this the save fails on the open-sprint index,
    /// and keeps failing on every sync until someone corrects the source.
    /// </summary>
    private async Task CompleteCollidingOpenSprints(List<Iteration> movedOpenSprints, CancellationToken cancellationToken)
    {
        if (movedOpenSprints.Count == 0)
            return;

        var teamIds = movedOpenSprints.Select(s => s.TeamId!.Value).Distinct().ToList();

        // Tracked, so a sprint already moved in this batch comes back as the same instance with its new team.
        var openInTargetTeams = await _workDbContext.Iterations
            .Where(i => i.TeamId != null && teamIds.Contains(i.TeamId.Value) && i.Started != null && i.Completed == null)
            .ToListAsync(cancellationToken);

        var now = _dateTimeProvider.Now;
        foreach (var teamId in teamIds)
        {
            var open = openInTargetTeams.Concat(movedOpenSprints)
                .Distinct()
                .Where(i => i.TeamId == teamId && i.Started is not null && i.Completed is null)
                .ToList();
            if (open.Count < 2)
                continue;

            var kept = open.FirstOrDefault(i => !movedOpenSprints.Contains(i))
                ?? open.MaxBy(i => i.Started)!;

            foreach (var sprint in open.Where(i => i != kept))
            {
                sprint.CompleteOnTeamMove(EventActor.Sync(null), now);
                _logger.LogWarning("Completed open sprint {SprintId} because the source moved it to team {TeamId}, which already has open sprint {OpenSprintId}.", sprint.Id, teamId, kept.Id);
            }
        }
    }

    private sealed record IterationSyncLog
    {
        public IterationSyncLog(int requested)
        {
            Requested = requested;
        }

        public int Requested { get; init; }
        public int Created { get; private set; }
        public int Updated { get; private set; }
        public int Deleted { get; private set; }
        public int Processed => Created + Updated;
        public int? LastExternalId { get; private set; }

        public void IterationRequested(int externalId)
        {
            LastExternalId = externalId;
        }

        public void IterationCreated()
        {
            Created++;
            LastExternalId = null;
        }

        public void IterationUpdated()
        {
            Updated++;
            LastExternalId = null;
        }

        public void IterationDeleted(int count)
        {
            Deleted = count;
        }
    }
}
