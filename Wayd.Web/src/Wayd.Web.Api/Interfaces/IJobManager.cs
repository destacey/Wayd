using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Web.Api.Interfaces;

public interface IJobManager
{
    Task RunPeopleSync(SyncType syncType, SyncTriggerSource trigger, Guid? connectionId, CancellationToken cancellationToken);
    Task RunWorkSync(SyncType syncType, SyncTriggerSource trigger, Guid? connectionId, CancellationToken cancellationToken);
    Task RunSyncIterations(CancellationToken cancellationToken);
    Task RunSyncStrategicThemes(CancellationToken cancellationToken);
    Task RunSyncProjects(CancellationToken cancellationToken);
    Task RunSyncTeams(CancellationToken cancellationToken);
    Task RunSyncEstimationScales(CancellationToken cancellationToken);
    Task RunSyncExternalSystems(CancellationToken cancellationToken);
    Task RunPortfolioRankRebalance(CancellationToken cancellationToken);
    Task RunImportStallRecovery(CancellationToken cancellationToken);
    Task RunImportRetentionSweep(CancellationToken cancellationToken);
    Task RunNotificationRetentionSweep(CancellationToken cancellationToken);
    Task RunAttachmentSweep(CancellationToken cancellationToken);
    Task RunEmployeeAccessEnd(CancellationToken cancellationToken);
    Task RunKpiSnapshots(CancellationToken cancellationToken);

    /// <summary>
    /// Repoints work items attributed to one external identity at the employee its mapping names when the job runs,
    /// after an admin maps, ignores or clears it.
    /// </summary>
    Task RunRepointWorkItemAttribution(Connector connector, string externalId, CancellationToken cancellationToken);
}
