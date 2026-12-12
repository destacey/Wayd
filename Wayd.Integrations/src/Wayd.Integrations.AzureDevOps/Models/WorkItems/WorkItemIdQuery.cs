namespace Wayd.Integrations.AzureDevOps.Models.WorkItems;

/// <summary>The ids a WIQL query returned, and when Azure DevOps ran it.</summary>
/// <param name="Ids">The distinct ids, in id order.</param>
/// <param name="AsOf">
/// When Azure DevOps ran the query's first page; null when it did not say. Every change made before it is in the
/// result, so a later query can start from it, whatever the items' own change times when they are fetched.
/// </param>
internal sealed record WorkItemIdQuery(int[] Ids, DateTimeOffset? AsOf);
