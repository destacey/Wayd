using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

public sealed record WorkItemLinkDto : IMapFrom<WorkItemLink>
{
    public Guid Id { get; set; }
    public required WorkItemDetailsNavigationDto Source { get; set; }
    public required WorkItemDetailsNavigationDto Target { get; set; }
    public required SimpleNavigationDto LinkType { get; set; }
    public Instant CreatedOn { get; set; }
    public EmployeeNavigationDto? CreatedBy { get; set; }
    public Instant? RemovedOn { get; set; }
    public EmployeeNavigationDto? RemovedBy { get; set; }
    public string? Comment { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItemLink, WorkItemLinkDto>()
            .Map(dest => dest.LinkType, src => SimpleNavigationDto.FromEnum(src.LinkType))
            .Map(dest => dest.CreatedBy, src => src.CreatedBy)
            .Map(dest => dest.RemovedBy, src => src.RemovedBy);
    }
}
