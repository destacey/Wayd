using Wayd.Common.Application.Metrics.Commands;
using Wayd.Common.Domain.Metrics;
using Wayd.Web.Api.Models.Kpis;

namespace Wayd.Web.Api.Models.Metrics;

/// <summary>A record's metric set, replacing the one it shows.</summary>
public sealed record SaveMetricSetRequest
{
    /// <summary>
    /// The metrics, in the order the record shows them: at least one and at most 20, each once. A metric newly added
    /// must apply to the record; one already in its set may stay though it no longer applies.
    /// </summary>
    public List<MetricChoiceRequest> Metrics { get; set; } = [];

    /// <summary>The command that saves the set on the record.</summary>
    public SaveMetricSetCommand ToSaveMetricSetCommand(string subjectType, Guid subjectId) =>
        new(subjectType, subjectId, [.. Metrics.Select(m => m.ToInput())]);
}

/// <summary>One metric in a record's metric set, and how it is read.</summary>
public sealed record MetricChoiceRequest
{
    /// <summary>The metric's code, as the get metric set endpoint lists it.</summary>
    public required string Code { get; set; }

    /// <summary>Whether the home page shows it as well as the record's own page. Left out: true.</summary>
    public bool? ShowOnHome { get; set; }

    /// <summary>
    /// The window it is computed over, in the unit and within the limits its `windowSetting` gives. Left out: the
    /// metric's default, which follows any change to it. Refused for a metric with no `windowSetting`.
    /// </summary>
    public MetricWindowRequest? Window { get; set; }

    /// <summary>
    /// How its items are sampled. Left out: the metric's default, which follows any change to it. Refused for a metric
    /// with no `defaultSampling`.
    /// </summary>
    public KpiSamplingRequest? Sampling { get; set; }

    /// <summary>The metric as the command takes it.</summary>
    public MetricChoiceInput ToInput() => new(Code, ShowOnHome ?? true, Window?.ToWindow(), Sampling?.ToSampling());
}

/// <summary>The span a metric is computed over.</summary>
public sealed record MetricWindowRequest
{
    /// <summary>How many days or periods.</summary>
    public required int Length { get; set; }

    /// <summary>`Days`, ending today in the record's time zone, or `Periods`, its most recent completed sprints or cadence periods.</summary>
    public required MetricWindowUnit Unit { get; set; }

    /// <summary>The window as the domain holds it; the command checks it against the metric.</summary>
    public MetricWindow ToWindow() => new(Length, Unit);
}

/// <summary>Checks the request's shape; whether each metric applies, and takes its settings, is the command's check.</summary>
public sealed class SaveMetricSetRequestValidator : CustomValidator<SaveMetricSetRequest>
{
    /// <summary>Builds the rules.</summary>
    public SaveMetricSetRequestValidator()
    {
        RuleFor(r => r.Metrics)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .NotEmpty()
            .WithMessage(MetricErrors.SetEmpty)
            .Must(m => m.Count <= MetricSet.MaxMetrics)
            .WithMessage(MetricErrors.SetTooLong)
            .Must(m => m.Select(c => c?.Code?.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == m.Count)
            .WithMessage(MetricErrors.MetricRepeated);

        RuleForEach(r => r.Metrics).NotNull().ChildRules(m =>
        {
            m.RuleFor(x => x.Code).NotEmpty().MaximumLength(MetricDescriptor.CodeMaxLength);
            m.RuleFor(x => x.Window!.Unit).IsInEnum().When(x => x.Window is not null);
            m.RuleFor(x => x.Window!.Length).GreaterThan(0).When(x => x.Window is not null);
        });
    }
}
