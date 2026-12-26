using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Organization.Application.Teams;
using Wayd.Organization.Application.Teams.Queries;
using Wayd.Organization.Domain;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Infrastructure;

namespace Wayd.Organization.Application.Tests.Infrastructure;

/// <summary>
/// Owners of the teams in a <see cref="FakeOrganizationDbContext"/>, answered by the platform's own ownership query and
/// writer over a business organization tree of two organizations, <see cref="Emea"/> and <see cref="Apac"/>.
/// </summary>
internal sealed class TeamOwnerTestHarness
{
    private readonly Mock<IFeatureFlags> _featureFlags = new();
    private readonly Mock<ICurrentPrincipal> _principal = new();

    public TeamOwnerTestHarness(FakeOrganizationDbContext organization)
    {
        OrganizationOwnershipSubjects.Register();

        Emea = Tree.Add("EMEA");
        Apac = Tree.Add("APAC");
        BusinessOrganizations.AddOrganizations(Tree.Root, Emea, Apac);

        SetCanViewOrganizations(true);
        var principal = _principal.Object;
        var owners = new GetRecordOwnersQueryHandler(
            BusinessOrganizations, new OwnershipSubjectResolver([new TeamOwnershipSubjectType(organization, principal)], principal));
        var dispatcher = new Mock<IDispatcher>();
        dispatcher
            .Setup(d => d.Send(It.IsAny<GetRecordOwnersQuery>(), It.IsAny<CancellationToken>()))
            .Returns((GetRecordOwnersQuery query, CancellationToken ct) => owners.Handle(query, ct));

        SetFeature(true);
        Reader = new TeamOwnerReader(organization, dispatcher.Object, _featureFlags.Object);
        OwnersHandler = new GetTeamOwnersQueryHandler(dispatcher.Object, _featureFlags.Object);
        Writer = new RecordOwnershipWriter(
            BusinessOrganizations, new TestingDateTimeProvider(new FakeClock(BusinessTree.Now)), _featureFlags.Object, principal);
    }

    public BusinessTree Tree { get; } = new();

    public BusinessOrganization Emea { get; }

    public BusinessOrganization Apac { get; }

    public FakeBusinessOrganizationsDbContext BusinessOrganizations { get; } = new();

    public TeamOwnerReader Reader { get; }

    public GetTeamOwnersQueryHandler OwnersHandler { get; }

    public RecordOwnershipWriter Writer { get; }

    /// <summary>Turns the business organizations feature on or off. On to begin with.</summary>
    public void SetFeature(bool enabled) =>
        _featureFlags.Setup(f => f.IsEnabled(FeatureFlags.Names.BusinessOrganizations, It.IsAny<CancellationToken>())).ReturnsAsync(enabled);

    /// <summary>Whether the caller can view business organizations. They can to begin with.</summary>
    public void SetCanViewOrganizations(bool canView) =>
        _principal.Setup(p => p.HasPermission(OwnershipSubjectResolver.ViewPermission, It.IsAny<CancellationToken>())).ReturnsAsync(canView);

    /// <summary>Sets a team's owner from a day on, as an earlier request would have.</summary>
    public void SetOwner(Guid teamId, BusinessOrganization owner, LocalDate from) =>
        BusinessOrganizations.AddOwnerships(
            RecordOwnership.Create(Tree.Tree, OrganizationOwnershipSubjects.Team, teamId, owner.Id, from, lastDay: null, EventActor.System, BusinessTree.Now).Value);

    /// <summary>Every owner staged so far, as the team, the organization's code and the first day.</summary>
    public (Guid TeamId, string Code, LocalDate Start, LocalDate? End)[] StagedOwners() =>
        [.. BusinessOrganizations.RecordOwnerships.AsEnumerable().SelectMany(o => o.Periods.Select(p =>
            (o.SubjectId, Tree.Tree.Find(p.OrganizationId)!.Code.Value, p.DateRange.Start, p.DateRange.End)))];
}
