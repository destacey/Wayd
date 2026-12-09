using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.Workspaces.Dtos;

/// <summary>
/// A compact reference to a workspace; its <c>key</c> is the workspace key that prefixes its work item keys.
/// </summary>
public sealed record WorkspaceNavigationDto : NavigationDto<Guid, string>, IMapFrom<Workspace>
{

}
