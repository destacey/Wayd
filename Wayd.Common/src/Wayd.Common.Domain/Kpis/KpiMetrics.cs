using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;

namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// The metrics the running application can compute for KPIs, contributed by whichever modules supply them.
/// </summary>
/// <remarks>
/// A registry rather than an enum, as <see cref="KpiSubjectTypes"/> is: a KPI holds a metric code it never
/// interprets, and a module adding a metric adds files to its own projects.
/// <para>
/// Register once at startup. Idempotent for the same descriptor instance; conflicting registrations for one code
/// throw rather than taking the last writer.
/// </para>
/// </remarks>
public static class KpiMetrics
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, KpiMetricDescriptor> Descriptors = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers a module's metrics. Safe to call more than once with the same descriptors.</summary>
    /// <exception cref="InvalidOperationException">A different descriptor is already registered under one of the codes.</exception>
    public static void Register(params KpiMetricDescriptor[] descriptors)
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
                        $"A different KPI metric is already registered as '{descriptor.Code}'. Codes are persisted on KPIs and must be unique across modules.");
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
    public static Result<KpiMetricDescriptor> Resolve(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result.Failure<KpiMetricDescriptor>(KpiErrors.MetricRequired);

        lock (Gate)
        {
            return Descriptors.TryGetValue(code.Trim(), out var descriptor)
                ? Result.Success(descriptor)
                : Result.Failure<KpiMetricDescriptor>(KpiErrors.UnknownMetric(code.Trim()));
        }
    }

    /// <summary>The metrics that can measure records of the given subject type, ordered by name.</summary>
    public static IReadOnlyCollection<KpiMetricDescriptor> For(string subjectType)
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

    /// <summary>Every registered metric, ordered by name.</summary>
    public static IReadOnlyCollection<KpiMetricDescriptor> All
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
