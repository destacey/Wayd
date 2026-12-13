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
    public SetTeamMetricDefaultsCommandValidator()
    {
        RuleFor(c => c.Methodology).IsInEnum();
        RuleFor(c => c.Metrics).NotNull();
    }
}

/// <summary>Resolves the chosen metrics, records those left out, and saves the methodology's choice as the current user.</summary>
public sealed class SetTeamMetricDefaultsCommandHandler(
    ISystemSettingsStore store,
    ICurrentUser currentUser)
    : ICommandHandler<SetTeamMetricDefaultsCommand>
{
    private readonly ISystemSettingsStore _store = store;
    private readonly ICurrentUser _currentUser = currentUser;

    public async Task<Result> Handle(SetTeamMetricDefaultsCommand request, CancellationToken cancellationToken)
    {
        var chosen = new List<MetricDescriptor>();
        foreach (var code in request.Metrics)
        {
            var resolved = MetricCatalogue.Resolve(code);
            if (resolved.IsFailure)
                return Result.Failure(resolved.Error);

            if (!AppliesTo(resolved.Value, request.Methodology))
                return Result.Failure($"{resolved.Value.Name} does not apply to {request.Methodology} teams.");

            chosen.Add(resolved.Value);
        }

        var included = chosen.Select(m => m.Code).ToList();
        var excluded = MetricCatalogue.For(TeamMetricRule.SubjectType)
            .Where(m => AppliesTo(m, request.Methodology))
            .Select(m => m.Code)
            .Except(included, StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Ordinal)
            .ToList();

        var current = await _store.Get<TeamMetricDefaultsSettings>(cancellationToken);
        var set = new MethodologyMetricSet { Methodology = request.Methodology, Metrics = included, Excluded = excluded };

        // The store validates the section, so the rules hold for every caller, not just this command.
        return await _store.Save(
            current.With(set),
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            cancellationToken);
    }

    /// <summary>Whether <paramref name="metric"/> applies to teams of <paramref name="methodology"/>, with a cadence or without.</summary>
    private static bool AppliesTo(MetricDescriptor metric, Methodology methodology) =>
        metric.TeamRules.Any(r => r.Methodology == methodology);
}
