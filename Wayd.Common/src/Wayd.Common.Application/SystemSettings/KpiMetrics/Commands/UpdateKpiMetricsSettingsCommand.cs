using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.KpiMetrics.Commands;

/// <summary>Saves the KPI metrics settings.</summary>
public sealed record UpdateKpiMetricsSettingsCommand(int SettleDays) : ICommand;

public sealed class UpdateKpiMetricsSettingsCommandHandler(
    ISystemSettingsStore store,
    ICurrentUser currentUser)
    : ICommandHandler<UpdateKpiMetricsSettingsCommand>
{
    private readonly ISystemSettingsStore _store = store;
    private readonly ICurrentUser _currentUser = currentUser;

    public async Task<Result> Handle(UpdateKpiMetricsSettingsCommand request, CancellationToken cancellationToken)
    {
        // The store validates the section, so the rules hold for every caller, not just this command.
        return await _store.Save(
            new KpiMetricsSettings { SettleDays = request.SettleDays },
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            cancellationToken);
    }
}
