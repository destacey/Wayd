using Wayd.Common.Application.ModuleManagement.Dtos;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.ModuleManagement.Queries;

/// <summary>
/// Every module declared in code, in declaration order, as first-run setup offers them: each module is
/// off (<see cref="ModuleDto.IsEnabled"/> false), as every module starts on a new instance. Reads nothing stored.
/// </summary>
public sealed record GetModuleDefinitionsQuery : IQuery<List<ModuleDto>>;

/// <summary>Handles <see cref="GetModuleDefinitionsQuery"/>.</summary>
public sealed class GetModuleDefinitionsQueryHandler : IQueryHandler<GetModuleDefinitionsQuery, List<ModuleDto>>
{
    /// <inheritdoc />
    public Task<List<ModuleDto>> Handle(GetModuleDefinitionsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult<List<ModuleDto>>([.. Modules.All.Select(m => ModuleDto.From(m, false))]);
}
