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
    public ResetTeamMetricDefaultsCommandValidator()
    {
        RuleFor(c => c.Methodology).IsInEnum();
    }
}

/// <summary>Drops the methodology's choice as the current user; does nothing when there is none.</summary>
public sealed class ResetTeamMetricDefaultsCommandHandler(
    ISystemSettingsStore store,
    ICurrentUser currentUser)
    : ICommandHandler<ResetTeamMetricDefaultsCommand>
{
    private readonly ISystemSettingsStore _store = store;
    private readonly ICurrentUser _currentUser = currentUser;

    public async Task<Result> Handle(ResetTeamMetricDefaultsCommand request, CancellationToken cancellationToken)
    {
        var current = await _store.Get<TeamMetricDefaultsSettings>(cancellationToken);
        if (current.For(request.Methodology) is null)
            return Result.Success();

        return await _store.Save(
            current.Without(request.Methodology),
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            cancellationToken);
    }
}
