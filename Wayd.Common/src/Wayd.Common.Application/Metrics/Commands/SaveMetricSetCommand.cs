using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Metrics.Commands;

/// <summary>
/// Saves a record's metric set, replacing its saved set or, the first time, its default set, which it stops
/// following. The change is recorded with both ends in the record's Activity.
/// </summary>
/// <param name="SubjectType">The record's registered subject type, such as <c>organization.team</c>.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="Metrics">The metrics, in the order the record shows them.</param>
public sealed record SaveMetricSetCommand(string SubjectType, Guid SubjectId, IReadOnlyList<MetricChoiceInput> Metrics) : ICommand;

/// <summary>One metric in a set being saved.</summary>
/// <param name="Code">The metric's code.</param>
/// <param name="ShowOnHome">Whether the home page shows it.</param>
/// <param name="Window">The window it is computed over; null for its default.</param>
/// <param name="Sampling">How its items are sampled; null for its default.</param>
public sealed record MetricChoiceInput(string Code, bool ShowOnHome, MetricWindow? Window, KpiSampling? Sampling);

/// <summary>Rejects a missing subject type, an empty id and a missing list of metrics.</summary>
public sealed class SaveMetricSetCommandValidator : CustomValidator<SaveMetricSetCommand>
{
    public SaveMetricSetCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(KpiSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.Metrics).NotNull();
        RuleForEach(c => c.Metrics).ChildRules(m =>
        {
            m.RuleFor(x => x.Code).NotEmpty().MaximumLength(MetricDescriptor.CodeMaxLength);
        });
    }
}

/// <summary>
/// Asks the subject type whether the caller may change the record's metrics, checks every metric against the
/// catalogue and the record, and creates or changes its saved set.
/// </summary>
public sealed class SaveMetricSetCommandHandler(
    IKpisDbContext dbContext,
    MetricSubjectResolver resolver,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<SaveMetricSetCommand>
{
    private readonly IKpisDbContext _dbContext = dbContext;
    private readonly MetricSubjectResolver _resolver = resolver;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    /// <summary>
    /// Saves the set, or fails without saving when the caller may not, a metric is unknown or named twice, a metric
    /// newly added does not apply to the record, or a metric's settings are ones it does not take.
    /// </summary>
    public async Task<Result> Handle(SaveMetricSetCommand request, CancellationToken cancellationToken)
    {
        var resolved = await _resolver.Resolve(request.SubjectType, request.SubjectId, cancellationToken);
        if (resolved.IsFailure)
            return Result.Failure(resolved.Error);
        if (resolved.Value is not { } subject)
            return Result.Failure(MetricAccessErrors.NotFound);
        if (!subject.Subject.CanManage)
            return Result.Failure(MetricAccessErrors.CannotManage);

        var id = MetricSet.IdFor(subject.SubjectType, subject.SubjectId);
        var saved = await _dbContext.MetricSets.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        var current = saved?.Metrics ?? subject.Subject.DefaultChoices;
        var choices = Choose(request.Metrics, subject.Subject, current);
        if (choices.IsFailure)
            return Result.Failure(choices.Error);

        var actor = EventActor.User(_currentUser.GetUserId(), await _currentPrincipal.GetEmployeeId(cancellationToken));
        var now = _dateTimeProvider.Now;

        if (saved is null)
        {
            var created = MetricSet.Create(subject.Descriptor, subject.SubjectId, current, choices.Value, actor, now);
            if (created.IsFailure)
                return Result.Failure(created.Error);

            _dbContext.MetricSets.Add(created.Value);
        }
        else
        {
            var changed = saved.ChangeMetrics(subject.Descriptor, choices.Value, actor, now);
            if (changed.IsFailure)
                return Result.Failure(changed.Error);
            if (!changed.Value)
                return Result.Success();
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || DbUpdateErrors.IsUniqueViolation(ex))
        {
            // Two first saves for one record meet at the key; two changes at the row version.
            return Result.Failure(MetricAccessErrors.Conflict);
        }

        return Result.Success();
    }

    /// <summary>
    /// The inputs as choices under each metric's registered code. A metric already in <paramref name="current"/> may
    /// stay though it no longer applies to the record, since one is never removed for that; one newly added must
    /// apply.
    /// </summary>
    /// <remarks>
    /// A saved metric <see cref="MetricCatalogue"/> no longer knows, such as one from a module switched off, is never
    /// listed to the caller, so it is carried over at the position it held: a save made while the module is off would
    /// otherwise remove it for good.
    /// </remarks>
    private static Result<IReadOnlyList<MetricChoice>> Choose(
        IReadOnlyList<MetricChoiceInput> inputs, MetricSubject subject, IReadOnlyList<MetricChoice> current)
    {
        var kept = new HashSet<string>(current.Select(c => c.Code), StringComparer.OrdinalIgnoreCase);
        var choices = new List<MetricChoice>(inputs.Count);

        foreach (var input in inputs)
        {
            var resolved = MetricCatalogue.Resolve(input.Code);
            if (resolved.IsFailure)
                return Result.Failure<IReadOnlyList<MetricChoice>>(resolved.Error);

            var metric = resolved.Value;
            if (!subject.Applies(metric) && !kept.Contains(metric.Code))
                return Result.Failure<IReadOnlyList<MetricChoice>>($"{metric.Name} does not apply to {subject.Name}.");

            var choice = new MetricChoice(metric.Code, input.ShowOnHome, input.Window, input.Sampling);
            if (choice.Validate(metric) is { } error)
                return Result.Failure<IReadOnlyList<MetricChoice>>(error);

            choices.Add(choice);
        }

        for (var i = 0; i < current.Count; i++)
        {
            if (MetricCatalogue.Resolve(current[i].Code).IsFailure)
                choices.Insert(Math.Min(i, choices.Count), current[i]);
        }

        return choices;
    }
}
