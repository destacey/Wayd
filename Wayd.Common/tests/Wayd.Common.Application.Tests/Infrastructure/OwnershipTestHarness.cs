using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Tests.Data;

namespace Wayd.Common.Application.Tests.Infrastructure;

/// <summary>
/// Two kinds of record of its own for the ownership handlers' tests, over the tree of
/// <see cref="BusinessOrganizationTestHarness"/>: a <see cref="Crew"/>, whose parents are dated as a team's are, and a
/// <see cref="Job"/>, which always belongs to one crew as a project does to a portfolio.
/// </summary>
internal sealed class OwnershipTestHarness
{
    public static readonly OwnershipSubjectTypeDescriptor Crew = new("test.ownership.crew", "Crew", "Crew");
    public static readonly OwnershipSubjectTypeDescriptor Job = new("test.ownership.job", "Job", "Job");

    public OwnershipTestHarness()
    {
        OwnershipSubjectTypes.Register(Crew, Job);
        SetCanView(true);
        Subjects = new([Crews, Jobs], Principal.Object);
        Scope = new(Organizations.Scope, Subjects);
        OwnersHandler = new(Organizations.DbContext, Subjects);
    }

    public BusinessOrganizationTestHarness Organizations { get; } = new();

    public Mock<ICurrentPrincipal> Principal { get; } = new();

    public TestSubjectType Crews { get; } = new(Crew);

    public TestSubjectType Jobs { get; } = new(Job);

    public OwnershipSubjectResolver Subjects { get; }

    public RecordOwnershipCommandScope Scope { get; }

    public GetRecordOwnersQueryHandler OwnersHandler { get; }

    /// <summary>Whether the caller can view business organizations. They can to begin with.</summary>
    public void SetCanView(bool canView) =>
        Principal.Setup(p => p.HasPermission("Permissions.BusinessOrganizations.View", It.IsAny<CancellationToken>())).ReturnsAsync(canView);

    /// <summary>Sets a crew's owner from a day, as an earlier request would have.</summary>
    public RecordOwnership SetOwner(Guid crewId, BusinessOrganization owner, LocalDate from)
    {
        var tree = Organizations.Tree.Tree;
        var ownership = tree.FindOwnership(Crew, crewId);
        if (ownership is null)
        {
            ownership = RecordOwnership.Create(tree, Crew, crewId, owner.Id, from, lastDay: null, EventActor.System, BusinessTree.Now).Value;
            Organizations.DbContext.AddOwnerships(ownership);
        }
        else if (ownership.ChangeOwner(tree, owner.Id, from, lastDay: null, EventActor.System, BusinessTree.Now) is { IsFailure: true } refused)
        {
            throw new InvalidOperationException(refused.Error);
        }

        ownership.ClearDomainEvents();
        return ownership;
    }

    /// <summary>A record's owners over the days, each as its code, first day, last day and the record it is set on.</summary>
    public async Task<(string Code, LocalDate Start, LocalDate End, Guid? SetOn)[]> Owners(
        OwnershipSubjectTypeDescriptor type, Guid id, LocalDate from, LocalDate to)
    {
        var result = await OwnersHandler.Handle(new GetRecordOwnersQuery(type.Key, [id], from, to), TestContext.Current.CancellationToken);
        return [.. result.Value.Of(id).Select(p => (Organizations.Tree.Tree.Find(p.OrganizationId)!.Code.Value, p.Start, p.End, p.SetOn?.SubjectId))];
    }
}

/// <summary>A subject type answering from what a test records on it.</summary>
internal sealed class TestSubjectType(OwnershipSubjectTypeDescriptor descriptor) : IOwnershipSubjectType
{
    private readonly List<OwnershipParentPeriod> _parents = [];

    public OwnershipSubjectTypeDescriptor Descriptor { get; } = descriptor;

    /// <summary>What the caller may do with every record; null when they can read none.</summary>
    public OwnershipSubjectAccess? Access { get; set; } = new("Record", CanAssign: true);

    /// <summary>How many times parents were read, so a test can tell a batch from a query per record.</summary>
    public int ParentReads { get; private set; }

    public void PutBeneath(Guid childId, OwnershipSubjectTypeDescriptor parentType, Guid parentId, LocalDate? start = null, LocalDate? end = null) =>
        _parents.Add(new(childId, parentType, parentId, start, end));

    public Task<OwnershipSubjectAccess?> Resolve(Guid subjectId, CancellationToken cancellationToken) => Task.FromResult(Access);

    public Task<IReadOnlyList<OwnershipParentPeriod>> GetParentPeriods(
        IReadOnlyCollection<Guid> subjectIds, LocalDate from, LocalDate to, CancellationToken cancellationToken)
    {
        ParentReads++;
        return Task.FromResult<IReadOnlyList<OwnershipParentPeriod>>(
            [.. _parents.Where(p => subjectIds.Contains(p.ChildId) && (p.Start is null || p.Start <= to) && (p.End is null || p.End >= from))]);
    }
}
