using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Interfaces.AppIntegrations;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.WorkExternalSystems.Commands;

/// <summary>
/// Brings the Work module's copies of the outside systems in line with AppIntegration, for a copy an event never
/// reached.
/// </summary>
/// <param name="Systems">Every outside system, as read from the source.</param>
/// <param name="AsOf">When the source was read, taken before the read began.</param>
/// <remarks>Systems are never deleted, so a copy with no source is left in place.</remarks>
public sealed record SyncWorkExternalSystemsCommand(IEnumerable<ISimpleExternalSystem> Systems, Instant AsOf) : ICommand, ILongRunningRequest;

public sealed class SyncWorkExternalSystemsCommandHandler(
    IWorkDbContext workDbContext,
    ILogger<SyncWorkExternalSystemsCommandHandler> logger)
    : ICommandHandler<SyncWorkExternalSystemsCommand>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly ILogger<SyncWorkExternalSystemsCommandHandler> _logger = logger;

    public async Task<Result> Handle(SyncWorkExternalSystemsCommand request, CancellationToken cancellationToken)
    {
        var existing = await _workDbContext.WorkExternalSystems
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        int createCount = 0;
        int updateCount = 0;
        foreach (var system in request.Systems)
        {
            if (!existing.TryGetValue(system.Id, out var copy))
            {
                await _workDbContext.WorkExternalSystems.AddAsync(new WorkExternalSystem(system, request.AsOf), cancellationToken);
                createCount++;
            }
            else if (copy.Resync(system, request.AsOf))
            {
                updateCount++;
            }
        }

        if (createCount + updateCount == 0)
            return Result.Success();

        await _workDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Successful Work {SystemActionType} for {CreateCount} created and {UpdateCount} updated outside systems.",
            SystemActionType.ServiceDataReplication, createCount, updateCount);

        return Result.Success();
    }
}
