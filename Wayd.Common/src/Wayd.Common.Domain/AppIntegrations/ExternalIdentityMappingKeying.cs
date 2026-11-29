using NodaTime;
using Wayd.Common.Domain.Events;

namespace Wayd.Common.Domain.AppIntegrations;

/// <summary>
/// Brings the mappings of one outside system down to one per person, each keyed by the system: where connections to
/// the system each recorded the same person, one mapping is kept (<see cref="ExternalIdentityMapping.ChooseKept"/>)
/// and the others are merged into it.
/// </summary>
/// <remarks>
/// Merging and keying are separate steps because the caller must save between them. A removed mapping may hold the
/// key the kept one is about to take, spelled in another case; the database compares the key without regard to case,
/// while EF orders a delete before an update only when the two values are identical, so saving both at once can
/// break the unique index.
/// </remarks>
public static class ExternalIdentityMappingKeying
{
    /// <summary>
    /// The mapping each person resolves through, without changing anything: where one person has several, the one
    /// <see cref="ExternalIdentityMapping.ChooseKept"/> keeps. For reading mappings a merge has not reached yet.
    /// </summary>
    public static IReadOnlyList<ExternalIdentityMapping> Kept(IEnumerable<ExternalIdentityMapping> mappings) =>
        People(mappings).Select(person => ExternalIdentityMapping.ChooseKept(person)).ToList();

    /// <summary>
    /// Merges the duplicates among <paramref name="mappings"/> into the mapping kept for each person.
    /// </summary>
    /// <param name="mappings">
    /// Mappings of one connector and outside system, as <see cref="ExternalIdentityScope.Includes"/> selects them.
    /// </param>
    /// <returns>
    /// The kept mapping of each person, and the mappings merged away, which the caller removes and saves before
    /// calling <see cref="AssignSystem"/>.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="mappings"/> mixes outside systems, which a scope's selection never does.
    /// </exception>
    public static ExternalIdentityMappingMergeResult Merge(
        IEnumerable<ExternalIdentityMapping> mappings,
        EventActor actor,
        Instant timestamp)
    {
        var kept = new List<ExternalIdentityMapping>();
        var merged = new List<ExternalIdentityMapping>();

        foreach (var person in People(mappings))
        {
            var keep = ExternalIdentityMapping.ChooseKept(person);

            foreach (var duplicate in person.Where(d => d.Id != keep.Id))
            {
                var result = duplicate.MergeInto(keep, actor, timestamp);
                if (result.IsFailure)
                    throw new InvalidOperationException(result.Error);

                merged.Add(duplicate);
            }

            kept.Add(keep);
        }

        return new ExternalIdentityMappingMergeResult(kept, merged);
    }

    /// <summary>
    /// Keys each of <paramref name="kept"/> not yet keyed by <paramref name="systemId"/>. Does nothing when the
    /// system is not known.
    /// </summary>
    /// <returns>The mappings this keyed.</returns>
    /// <exception cref="InvalidOperationException">
    /// A mapping belongs to another outside system, which a scope's selection never includes.
    /// </exception>
    public static IReadOnlyList<ExternalIdentityMapping> AssignSystem(
        IEnumerable<ExternalIdentityMapping> kept,
        string? systemId,
        EventActor actor,
        Instant timestamp)
    {
        if (string.IsNullOrWhiteSpace(systemId))
            return [];

        var assigned = new List<ExternalIdentityMapping>();
        foreach (var mapping in kept.Where(m => m.SystemId is null))
        {
            var result = mapping.AssignSystem(systemId, actor, timestamp);
            if (result.IsFailure)
                throw new InvalidOperationException(result.Error);

            assigned.Add(mapping);
        }

        return assigned;
    }

    /// <summary>
    /// The mappings grouped by person. Without regard to case, as the database's unique index compares external ids.
    /// </summary>
    private static IEnumerable<List<ExternalIdentityMapping>> People(IEnumerable<ExternalIdentityMapping> mappings) =>
        mappings
            .GroupBy(m => (m.Connector, m.ExternalId.ToUpperInvariant()))
            .Select(person => person.ToList());
}

/// <summary>What <see cref="ExternalIdentityMappingKeying.Merge"/> kept and what it merged away.</summary>
/// <param name="Kept">One mapping per person.</param>
/// <param name="Merged">The mappings merged into a kept one, for the caller to remove.</param>
public sealed record ExternalIdentityMappingMergeResult(
    IReadOnlyList<ExternalIdentityMapping> Kept,
    IReadOnlyList<ExternalIdentityMapping> Merged);
