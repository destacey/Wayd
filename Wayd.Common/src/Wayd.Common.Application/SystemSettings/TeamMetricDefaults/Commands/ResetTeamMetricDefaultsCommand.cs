using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Commands;

/// <summary>
/// Returns one methodology's default team set to the one Wayd ships, dropping the organization's choice for it.
/// </summary>
/// <param name="Methodology">The methodology whose choice is dropped.</param>
public sealed record ResetTeamMetricDefaultsCommand(Methodology Methodology) : ICommand;

/// <summary>Requires a defined methodology.</summary>
public sealed class ResetTeamMetricDefaultsCommandValidator : AbstractValidator<ResetTeamMetricDefaultsCommand>
{
    /// <summary>Builds the rules.</summary>
    public ResetTeamMetricDefaultsCommandValidator()
    {
        RuleFor(c => c.Methodology).IsInEnum();
    }
}

/// <summary>Drops the methodology's choice as the current user; saves nothing when there is none.</summary>
public sealed class ResetTeamMetricDefaultsCommandHandler(
    ISystemSettingsStore store,
    ICurrentUser currentUser)
    : ICommandHandler<ResetTeamMetricDefaultsCommand>
{
    private readonly ISystemSettingsStore _store = store;
    private readonly ICurrentUser _currentUser = currentUser;

    /// <summary>Drops the choice, failing only when another save of the section got in first.</summary>
    public async Task<Result> Handle(ResetTeamMetricDefaultsCommand request, CancellationToken cancellationToken) =>
        // Built on the stored choices, not a cached read, so a save of another methodology on another instance stands.
        await _store.Update<TeamMetricDefaultsSettings>(
            current => current.Without(request.Methodology),
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            cancellationToken);
}
