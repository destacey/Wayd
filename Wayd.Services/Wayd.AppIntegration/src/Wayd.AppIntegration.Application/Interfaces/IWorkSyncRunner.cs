using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.AppIntegration.Application.Interfaces;

public interface IWorkSyncRunner : ISaga
{
    Task<Result> Run(SyncType syncType, SyncTriggerSource trigger, CancellationToken cancellationToken);
    Task<Result> Run(Guid connectionId, SyncType syncType, SyncTriggerSource trigger, CancellationToken cancellationToken);
}
