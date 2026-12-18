using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Commands;

/// <summary>
/// Chooses the metrics in one methodology's default team set, and their order, replacing any earlier choice for it.
/// The metrics that apply to the methodology and are not named are recorded as left out.
/// </summary>
/// <param name="Methodology">The methodology the set is for.</param>
/// <param name="Metrics">The codes of the metrics in the set, in the order teams show them.</param>
public sealed record SetTeamMetricDefaultsCommand(Methodology Methodology, IReadOnlyList<string> Metrics) : ICommand;

/// <summary>Requires a defined methodology and a list of metrics.</summary>
public sealed class SetTeamMetricDefaultsCommandValidator : AbstractValidator<SetTeamMetricDefaultsCommand>
{
    /// <summary>Builds the rules.</summary>
    public SetTeamMetricDefaultsCommandValidator()
    {
        RuleFor(c => c.Methodology).IsInEnum();
        RuleFor(c => c.Metrics).NotNull();
    }
}

/// <summary>
/// Resolves the chosen metrics, checks they make a set every team of the methodology can show, and saves the
/// methodology's choice as the current user.
/// </summary>
public sealed class SetTeamMetricDefaultsCommandHandler(
    ISystemSettingsStore store,
    ICurrentUser currentUser)
    : ICommandHandler<SetTeamMetricDefaultsCommand>
{
    private readonly ISystemSettingsStore _store = store;
    private readonly ICurrentUser _currentUser = currentUser;

    /// <summary>
    /// Saves the choice, or fails without saving when a code is unknown or named twice, a metric does not apply to the
    /// methodology, or no chosen metric applies to its teams without a reporting cadence.
    /// </summary>
    public async Task<Result> Handle(SetTeamMetricDefaultsCommand request, CancellationToken cancellationToken)
    {
        var chosen = new List<MetricDescriptor>();
        foreach (var code in request.Metrics)
        {
            var resolved = MetricCatalogue.Resolve(code);
            if (resolved.IsFailure)
                return Result.Failure(resolved.Error);

            var metric = resolved.Value;
            if (!metric.TeamRules.Any(r => r.Methodology == request.Methodology))
                return Result.Failure($"{metric.Name} does not apply to {request.Methodology} teams.");

            if (chosen.Contains(metric))
                return Result.Failure("A default set names each metric once.");

            chosen.Add(metric);
        }

        var metrics = MetricCatalogue.For(TeamMetricRule.SubjectType);
        if (!chosen.Any(m => m.AppliesToTeam(request.Methodology, hasCadence: false)))
        {
            return Result.Failure(
                $"A {request.Methodology} default set needs at least one metric that teams without a reporting cadence can show.");
        }

        // Built on the stored choice, not a cached read, so a save of another methodology on another instance stands.
        return await _store.Update<TeamMetricDefaultsSettings>(
            current => current.Choose(request.Methodology, chosen, metrics),
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            cancellationToken);
    }
}
