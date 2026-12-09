using System.Linq.Expressions;
using Wayd.Common.Application.Models.Organizations;
using Wayd.Work.Domain.Interfaces;

namespace Wayd.Work.Application.Extensions;

public static class TeamIdOrCodeExtensions
{
    public static Expression<Func<T, bool>> CreateWorkTeamFilter<T>(this TeamIdOrCode idOrCode)
        where T : IHasOptionalWorkTeam
    {
        return idOrCode.Match<Expression<Func<T, bool>>>(
            id => x => x.TeamId == id,
            code => x => x.Team != null && x.Team.Code == code
        );
    }
}
