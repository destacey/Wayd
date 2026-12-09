using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Extensions;
using Wayd.Planning.Domain.Enums;
using Wayd.Planning.Domain.Models.PlanningPoker;

namespace Wayd.Planning.Application.PokerSessions.Dtos;

/// <summary>A planning poker session in a list of sessions.</summary>
public sealed record PokerSessionListDto : IMapFrom<PokerSession>
{
    /// <summary>The session's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The session's numeric key, an alternate to its <c>id</c>.</summary>
    public int Key { get; set; }
    /// <summary>The session's name.</summary>
    public required string Name { get; set; }
    /// <summary>The session's status, by display name: Active (open for voting) or Completed.</summary>
    public required string Status { get; set; }

    /// <summary>
    /// Public: anyone with the poker View permission can see and join the session. Private: only the people on it.
    /// </summary>
    public Visibility Visibility { get; set; }

    /// <summary>
    /// The record the session belongs to, such as an intake desk, or null for a standalone session.
    /// </summary>
    public PokerSessionHostDto? Host { get; set; }

    /// <summary>
    /// The employees who run the session.
    /// </summary>
    public List<EmployeeNavigationDto> Facilitators { get; set; } = [];

    /// <summary>
    /// Everyone who has joined the session, voting or not, in the order they joined.
    /// </summary>
    public List<EmployeeNavigationDto> Participants { get; set; } = [];

    /// <summary>How many rounds the session has.</summary>
    public int RoundCount { get; set; }

    /// <summary>
    /// Whether the caller runs the session, as a facilitator, a manager of its host or a poker administrator.
    /// Always false for a read-only token.
    /// </summary>
    public bool CanManage { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<PokerSession, PokerSessionListDto>()
            .Map(dest => dest.Status, src => src.Status.GetDisplayName())
            .Map(dest => dest.Facilitators, src => src.Facilitators.OrderBy(f => f.Employee!.Name.FirstName).ThenBy(f => f.Employee!.Name.LastName).Select(f => EmployeeNavigationDto.From(f.Employee!)))
            .Map(dest => dest.Participants, src => src.Members
                .OrderBy(m => m.JoinedOn)
                .Select(m => EmployeeNavigationDto.From(m.Employee!)))
            .Ignore(dest => dest.CanManage)
            .Map(dest => dest.RoundCount, src => src.Rounds.Count);
    }
}
