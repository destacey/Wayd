using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.ProjectPortfolioManagement.Application.Common;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

/// <summary>
/// A caller whose standing comes only from the roles they hold on the record or its ancestors: no PPM administrator
/// grant. A handler that fails to load those roles refuses this caller, which is what these tests catch.
/// </summary>
public static class PpmLeader
{
    /// <summary>A principal linked to <paramref name="employeeId"/> without the PPM administrator grant.</summary>
    public static ICurrentPrincipal Principal(Guid employeeId)
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal
            .Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>()))
            .ReturnsAsync(employeeId);
        principal
            .Setup(p => p.HasPermission(PpmAuthorizationExtensions.PpmAdministratorPermission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        return principal.Object;
    }
}
