using Microsoft.EntityFrameworkCore;
using Wayd.AppIntegration.Domain.Models.Workday;
using Wayd.Common.Application.Interfaces.ExternalPeople;

namespace Wayd.AppIntegration.Application.Connections.Commands.Workday;

/// <summary>
/// Re-runs the init probe against an existing Workday connection. Triggered by the admin from the
/// connection detail page ("Test Connection" button). Updates the connection's
/// <c>LastInit*</c> fields on <see cref="Wayd.AppIntegration.Domain.Models.Workday.WorkdayConnectionConfiguration"/> and <see cref="Wayd.AppIntegration.Domain.Models.Connection.IsValidConfiguration"/>.
/// </summary>
public sealed record InitWorkdayConnectionCommand(Guid Id) : ICommand<ConnectionInitResult>;

public sealed class InitWorkdayConnectionCommandHandler(
    IAppIntegrationDbContext appIntegrationDbContext,
    IDateTimeProvider dateTimeProvider,
    IWorkdayConnectionInitializer initializer) : ICommandHandler<InitWorkdayConnectionCommand, ConnectionInitResult>
{
    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IWorkdayConnectionInitializer _initializer = initializer;

    public async Task<Result<ConnectionInitResult>> Handle(InitWorkdayConnectionCommand request, CancellationToken cancellationToken)
    {
        var connection = await _appIntegrationDbContext.WorkdayConnections
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (connection is null)
            return Result.Failure<ConnectionInitResult>($"Workday connection {request.Id} not found.");

        var context = new WorkdayRequestContext(
            connection.Configuration.SoapEndpoint,
            connection.Configuration.TenantAlias,
            connection.Configuration.WsdlVersion,
            new WorkdayCredentials(connection.Configuration.IsuUsername, connection.Configuration.IsuPassword),
            connection.Configuration.WorkerKey,
            connection.Configuration.IncludeInactive,
            IncrementalUpdatedFrom: null,
            UseUserIdAsEmailFallback: connection.Configuration.UseUserIdAsEmailFallback,
            UsePreferredName: connection.Configuration.UsePreferredName,
            NormalizeNameCasing: connection.Configuration.NormalizeNameCasing,
            DepartmentOrganizationTypeId: connection.Configuration.DepartmentOrganizationTypeId,
            // No exclusions: the probe shows admins everything the ISU can read, including workers
            // they are about to filter out at sync time.
            OrgExclusions: null);

        var result = await _initializer.Initialize(context, cancellationToken);

        connection.RecordInitResult(
            result.IsValid,
            result.MissingRequiredFields,
            result.Warnings,
            result.AuthError,
            result.DiscoveredOrgTypes?.Select(d => new WorkdayOrgType(d.TypeId, d.DisplayName, d.Count)).ToList(),
            _dateTimeProvider.Now.ToDateTimeOffset());

        await _appIntegrationDbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(result);
    }
}
