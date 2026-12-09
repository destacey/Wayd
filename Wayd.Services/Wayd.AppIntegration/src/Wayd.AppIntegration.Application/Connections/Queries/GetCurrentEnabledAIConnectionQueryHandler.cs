using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Requests.AppIntegration;

namespace Wayd.AppIntegration.Application.Connections.Queries;

public sealed class GetAIConnectionQueryHandler(IAppIntegrationDbContext appIntegrationDbContext) : IQueryHandler<GetAIConnectionQuery, EnabledAIConnectionDto>
{
    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;

    public async Task<EnabledAIConnectionDto> Handle(GetAIConnectionQuery request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
