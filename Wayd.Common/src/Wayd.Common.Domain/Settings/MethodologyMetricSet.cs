using Wayd.Common.Domain.Enums.Organization;

namespace Wayd.Common.Domain.Settings;

/// <summary>
/// An organization's choice of the metrics in one methodology's default team set: those in it, in order, and those
/// it was offered and left out.
/// </summary>
/// <remarks>
/// A metric in neither list was not in the catalogue when the choice was made, so the choice says nothing of it and
/// it follows the catalogue (<see cref="TeamMetricDefaultsSettings.DefaultTeamSet(Methodology, bool)"/>). A code
/// the catalogue does not know, such as one from a module switched off, is kept and read as absent, so switching
/// the module back on restores it where it was.
/// </remarks>
public sealed record MethodologyMetricSet
{
    /// <summary>The methodology the set is for.</summary>
    public Methodology Methodology { get; init; }

    /// <summary>The codes of the metrics in the default set, in the order teams show them.</summary>
    /// <remarks>Never null: a null given, or read from storage, is an empty list.</remarks>
    public IReadOnlyList<string> Metrics { get; init => field = value ?? []; } = [];

    /// <summary>
    /// The codes of the metrics that applied to the methodology when the choice was made and were left out of the set.
    /// </summary>
    /// <remarks>Never null: a null given, or read from storage, is an empty list.</remarks>
    public IReadOnlyList<string> Excluded { get; init => field = value ?? []; } = [];

    /// <summary>
    /// Compares the lists by their codes in order, so a section read back from storage equals the one saved and a
    /// save that changes nothing is recognized.
    /// </summary>
    public bool Equals(MethodologyMetricSet? other) =>
        other is not null
        && Methodology == other.Methodology
        && Metrics.SequenceEqual(other.Metrics, StringComparer.Ordinal)
        && Excluded.SequenceEqual(other.Excluded, StringComparer.Ordinal);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Methodology);
        foreach (var code in Metrics)
            hash.Add(code, StringComparer.Ordinal);
        hash.Add(Metrics.Count);
        foreach (var code in Excluded)
            hash.Add(code, StringComparer.Ordinal);
        return hash.ToHashCode();
    }
}
