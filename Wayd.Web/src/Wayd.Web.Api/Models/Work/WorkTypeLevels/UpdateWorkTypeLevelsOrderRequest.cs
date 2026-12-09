namespace Wayd.Web.Api.Models.Work.WorkTypeLevels;

/// <summary>Sets new positions for Portfolio-tier work type levels.</summary>
public class UpdateWorkTypeLevelsOrderRequest
{
    /// <summary>Maps each Portfolio-tier level's id to its new position, 1 being the top, such as <c>{ "12": 1, "14": 2 }</c>. Levels left out keep their position; the request is refused if two Portfolio levels would end up at the same position.</summary>
    public Dictionary<int, int> Levels { get; set; } = [];
}
