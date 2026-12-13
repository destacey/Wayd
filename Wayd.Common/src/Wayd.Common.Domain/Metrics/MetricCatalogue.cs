using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// Every metric the running application can calculate, contributed by whichever modules supply them: the one list
/// that records' pages show metrics from and that KPIs are computed from.
/// </summary>
/// <remarks>
/// A registry rather than an enum, as <see cref="KpiSubjectTypes"/> is: what stores a metric holds a code it never
/// interprets, and a module adding a metric adds files to its own projects. The metrics a KPI can be computed from are
/// the subset <see cref="KpiMetrics"/> holds.
/// <para>
/// Register once at startup. Idempotent for the same descriptor instance; conflicting registrations for one code, or
/// two metrics at one position of a methodology's default set, throw rather than taking the last writer.
/// </para>
/// </remarks>
public static class MetricCatalogue
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, MetricDescriptor> Descriptors = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers a module's metrics. Safe to call more than once with the same descriptors.</summary>
    /// <exception cref="InvalidOperationException">
    /// A different descriptor is already registered under one of the codes, or another metric already holds one of
    /// the default positions.
    /// </exception>
    public static void Register(params MetricDescriptor[] descriptors)
    {
        Guard.Against.Null(descriptors, nameof(descriptors));

        lock (Gate)
        {
            foreach (var descriptor in descriptors)
            {
                Guard.Against.Null(descriptor, nameof(descriptors));

                if (Descriptors.TryGetValue(descriptor.Code, out var existing))
                {
                    if (ReferenceEquals(existing, descriptor))
                        continue;

                    throw new InvalidOperationException(
                        $"A different metric is already registered as '{descriptor.Code}'. Codes are persisted and must be unique across modules.");
                }

                foreach (var rule in descriptor.TeamRules.Where(r => r.DefaultPosition is not null))
                {
                    var holder = Descriptors.Values.FirstOrDefault(d =>
                        d.TeamRules.Any(r => r.Methodology == rule.Methodology && r.DefaultPosition == rule.DefaultPosition));
                    if (holder is not null)
                        throw new InvalidOperationException(
                            $"'{holder.Code}' already holds position {rule.DefaultPosition} of the {rule.Methodology} default set, so '{descriptor.Code}' cannot.");
                }

                Descriptors[descriptor.Code] = descriptor;
            }
        }
    }

    /// <summary>Resolves a registered metric, or fails when the code is unknown.</summary>
    /// <remarks>
    /// A <see cref="Result{T}"/> rather than a throw: the code arrives from a caller or the database, so an unknown
    /// one is a bad request or a removed metric, not a crash.
    /// </remarks>
    public static Result<MetricDescriptor> Resolve(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result.Failure<MetricDescriptor>(MetricErrors.MetricRequired);

        lock (Gate)
        {
            return Descriptors.TryGetValue(code.Trim(), out var descriptor)
                ? Result.Success(descriptor)
                : Result.Failure<MetricDescriptor>(MetricErrors.UnknownMetric(code.Trim()));
        }
    }

    /// <summary>The metrics that apply to records of the given subject type, ordered by name.</summary>
    public static IReadOnlyCollection<MetricDescriptor> For(string subjectType)
    {
        lock (Gate)
        {
            return Descriptors.Values
                .Where(d => d.AppliesTo(subjectType))
                .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .ToList()
                .AsReadOnly();
        }
    }

    /// <summary>
    /// The metrics a team of <paramref name="methodology"/> shows until something else chooses them, by their
    /// position in that methodology's default set, as the modules declared it.
    /// </summary>
    public static IReadOnlyList<MetricDescriptor> DefaultTeamSet(Methodology methodology, bool hasCadence)
    {
        lock (Gate)
        {
            return Descriptors.Values
                .Select(d => (Metric: d, Position: d.DefaultPosition(methodology, hasCadence)))
                .Where(p => p.Position is not null)
                .OrderBy(p => p.Position)
                .Select(p => p.Metric)
                .ToList()
                .AsReadOnly();
        }
    }

    /// <summary>Every registered metric, ordered by name.</summary>
    public static IReadOnlyCollection<MetricDescriptor> All
    {
        get
        {
            lock (Gate)
            {
                return Descriptors.Values.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList().AsReadOnly();
            }
        }
    }
}
