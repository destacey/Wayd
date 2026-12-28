using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Organization.Application.EmployeeCapacities;

namespace Wayd.Organization.Application.Tests.Infrastructure;

/// <summary>A caller for the time away tests: who they are, whether they may manage everyone's time away, and whether their token is read-only.</summary>
internal static class TestPrincipal
{
    /// <summary>A caller linked to <paramref name="employeeId"/>, or to no employee when it is null.</summary>
    public static ICurrentPrincipal LinkedTo(Guid? employeeId, bool managesAllTimeAway = false, bool readOnly = false)
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>())).ReturnsAsync(employeeId);
        principal.Setup(p => p.HasPermission(TimeAwayAuthorization.ManagePermission, It.IsAny<CancellationToken>())).ReturnsAsync(managesAllTimeAway && !readOnly);
        principal.Setup(p => p.HoldsPermission(TimeAwayAuthorization.ManagePermission, It.IsAny<CancellationToken>())).ReturnsAsync(managesAllTimeAway);
        principal.Setup(p => p.IsReadOnly).Returns(readOnly);
        return principal.Object;
    }
}
