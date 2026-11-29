using Wayd.Common.Domain.Authorization;

namespace Wayd.Common.Application.Search;

/// <summary>Decides which global search categories a caller may see.</summary>
public static class SearchCategoryAccess
{
    /// <summary>
    /// Whether the caller may search a category whose records the View permission on <paramref name="resource"/>
    /// guards — the permission its list endpoint requires — so search never returns a kind of record the caller
    /// could not list directly. It decides what the caller sees, so a read-only token searches what its user can.
    /// </summary>
    public static Task<bool> CanSearch(this ICurrentPrincipal currentPrincipal, string resource, CancellationToken cancellationToken) =>
        currentPrincipal.HoldsPermission(ApplicationPermission.NameFor(ApplicationAction.View, resource), cancellationToken);
}
