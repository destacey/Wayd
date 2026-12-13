using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.ModuleManagement.Dtos;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.ModuleManagement.Queries;

/// <summary>Every module declared in code, in declaration order, with whether it is on.</summary>
public sealed record GetModulesQuery : IQuery<List<ModuleDto>>;

/// <summary>Handles <see cref="GetModulesQuery"/>. A module with no stored switch reads as off.</summary>
public sealed class GetModulesQueryHandler(IFeatureManagementDbContext dbContext) : IQueryHandler<GetModulesQuery, List<ModuleDto>>
{
    private readonly IFeatureManagementDbContext _dbContext = dbContext;

    /// <inheritdoc />
    public async Task<List<ModuleDto>> Handle(GetModulesQuery request, CancellationToken cancellationToken)
    {
        var enabled = await _dbContext.ModuleSwitches
            .AsNoTracking()
            .Where(m => m.IsEnabled)
            .Select(m => m.Name)
            .ToListAsync(cancellationToken);
        var on = enabled.ToHashSet(StringComparer.OrdinalIgnoreCase);

        return [.. Modules.All.Select(m => ModuleDto.From(m, on.Contains(m.Name)))];
    }
}
