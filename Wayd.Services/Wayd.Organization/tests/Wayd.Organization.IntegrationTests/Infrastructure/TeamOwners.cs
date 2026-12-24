using Moq;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Interfaces;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Organization.Application.Teams;
using Wayd.Organization.Domain;

namespace Wayd.Organization.IntegrationTests.Infrastructure;

/// <summary>Builds the pieces that read and write a team's owner over a real context, with the feature on or off.</summary>
internal static class TeamOwners
{
    public static TeamOwnerReader Reader(WaydDbContext context, bool featureOn = false)
    {
        OrganizationOwnershipSubjects.Register();
        var principal = Mock.Of<ICurrentPrincipal>();
        var handler = new GetRecordOwnersQueryHandler(context, new OwnershipSubjectResolver([new TeamOwnershipSubjectType(context, principal)], principal));
        var dispatcher = new Mock<IDispatcher>();
        dispatcher
            .Setup(d => d.Send(It.IsAny<GetRecordOwnersQuery>(), It.IsAny<CancellationToken>()))
            .Returns((GetRecordOwnersQuery query, CancellationToken ct) => handler.Handle(query, ct));

        return new TeamOwnerReader(context, dispatcher.Object, Flags(featureOn));
    }

    public static RecordOwnershipWriter Writer(WaydDbContext context, IDateTimeProvider dateTimeProvider)
    {
        OrganizationOwnershipSubjects.Register();
        var principal = Mock.Of<ICurrentPrincipal>(p => p.HasPermission(It.IsAny<string>(), It.IsAny<CancellationToken>()) == Task.FromResult(true));
        return new RecordOwnershipWriter(context, dateTimeProvider, Flags(true), principal);
    }

    private static IFeatureFlags Flags(bool on) =>
        Mock.Of<IFeatureFlags>(f => f.IsEnabled(It.IsAny<string>(), It.IsAny<CancellationToken>()) == Task.FromResult(on));
}
