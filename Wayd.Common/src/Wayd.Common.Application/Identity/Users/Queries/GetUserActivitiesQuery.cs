using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events.Identity;

namespace Wayd.Common.Application.Identity.Users.Queries;

/// <summary>
/// Retrieves activity history for a user account, newest first, including the activity of the personal access
/// tokens it owns. Null when the user does not exist. When they turned on admin access, and why, is included only
/// for the user themselves and for holders of <c>Permissions.AccessElevations.View</c>.
/// </summary>
public sealed record GetUserActivitiesQuery(string UserId, PageRequest Paging)
    : IQuery<Result<PagedResponse<ActivityLogDto>?>>, IPagedQuery;

/// <summary>Bounds the page a caller may ask for.</summary>
public sealed class GetUserActivitiesQueryValidator : PagedQueryValidator<GetUserActivitiesQuery>;

public sealed class GetUserActivitiesQueryHandler(
    IWaydDbContext waydDbContext,
    IUserService userService,
    IActivityLogReader activityLogReader,
    ICurrentUser currentUser,
    ICurrentPrincipal currentPrincipal)
    : IQueryHandler<GetUserActivitiesQuery, Result<PagedResponse<ActivityLogDto>?>>
{
    private const string UserType = "ApplicationUser";
    private const string PersonalAccessTokenType = "PersonalAccessToken";

    private static readonly string ViewElevationsPermission =
        ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.AccessElevations);

    /// <summary>The events that say when a user had admin access, to which areas and why.</summary>
    internal static readonly IReadOnlyCollection<string> ElevationEventTypes =
    [
        nameof(ApplicationUserElevationStartedEvent),
        nameof(ApplicationUserElevationAreasAddedEvent),
        nameof(ApplicationUserElevationEndedEvent),
    ];

    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly IUserService _userService = userService;
    private readonly IActivityLogReader _activityLogReader = activityLogReader;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    public async Task<Result<PagedResponse<ActivityLogDto>?>> Handle(
        GetUserActivitiesQuery request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.UserId, out var userId)
            || await _userService.GetAsync(request.UserId, cancellationToken) is null)
        {
            return Result.Success<PagedResponse<ActivityLogDto>?>(null);
        }

        var activities = await MaySeeElevations(userId, cancellationToken)
            ? await _activityLogReader.Read(userId, UserType, request.Paging, cancellationToken)
            : await _activityLogReader.ReadWithoutEventTypes(userId, UserType, ElevationEventTypes, request.Paging, cancellationToken);

        return Result.Success<PagedResponse<ActivityLogDto>?>(await ResolveRaisedOn(activities, cancellationToken));
    }

    private async Task<bool> MaySeeElevations(Guid userId, CancellationToken cancellationToken) =>
        (Guid.TryParse(_currentUser.GetUserId(), out var callerId) && callerId == userId)
        || await _currentPrincipal.HoldsPermission(ViewElevationsPermission, cancellationToken);

    /// <summary>
    /// Names the token each related entry was raised on. A token has no key, so the navigation carries 0; a
    /// deleted token is gone and stays unnamed, though its deletion entry carries the name.
    /// </summary>
    private async Task<PagedResponse<ActivityLogDto>> ResolveRaisedOn(
        PagedResponse<ActivityLogDto> activities, CancellationToken cancellationToken)
    {
        var tokenIds = activities.Items
            .Where(a => a.IsRelated && a.AggregateType == PersonalAccessTokenType)
            .Select(a => a.AggregateId)
            .Distinct()
            .ToList();

        if (tokenIds.Count == 0)
        {
            return activities;
        }

        var tokens = await _waydDbContext.PersonalAccessTokens
            .Where(t => tokenIds.Contains(t.Id))
            .Select(t => new { t.Id, t.Name })
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        return activities with
        {
            Items = [.. activities.Items.Select(a =>
                a.IsRelated && a.AggregateType == PersonalAccessTokenType && tokens.TryGetValue(a.AggregateId, out var name)
                    ? a with { RaisedOn = NavigationDto.Create(a.AggregateId, 0, name) }
                    : a)],
        };
    }
}
