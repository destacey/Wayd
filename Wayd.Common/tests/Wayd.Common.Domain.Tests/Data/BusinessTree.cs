using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Tests.Shared.Extensions;

namespace Wayd.Common.Domain.Tests.Data;

/// <summary>
/// A business organization tree built through the domain, for tests that change it. Every organization is saved, as far
/// as its events can tell: it has a key and no events waiting.
/// </summary>
public sealed class BusinessTree
{
    /// <summary>The first day of every organization added without one.</summary>
    public static readonly LocalDate Start = new(2026, 1, 1);

    private int _nextKey = 1;

    public BusinessTree()
    {
        Root = Saved(BusinessOrganization.CreateRoot("Company", new BusinessOrganizationCode("COMPANY"), null, EventActor.System, Now).Value);
        Tree = new BusinessOrganizationTree([Root], []);
    }

    /// <summary>The moment every change is made at.</summary>
    public static Instant Now { get; } = Instant.FromUtc(2026, 6, 1, 9, 0);

    public BusinessOrganization Root { get; }

    public BusinessOrganizationTree Tree { get; }

    /// <summary>Adds an organization named by its code beneath a parent, the root unless given.</summary>
    public BusinessOrganization Add(string code, BusinessOrganization? parent = null, LocalDate? start = null, LocalDate? end = null) =>
        Saved(BusinessOrganization.Create(Tree, code, new BusinessOrganizationCode(code), null, null, (parent ?? Root).Id, start ?? Start, end, EventActor.System, Now).Value);

    /// <summary>Adds a chain of organizations, each beneath the one before, the first beneath <paramref name="parent"/>.</summary>
    public BusinessOrganization[] AddChain(string prefix, int length, BusinessOrganization? parent = null)
    {
        var chain = new BusinessOrganization[length];
        for (var i = 0; i < length; i++)
            chain[i] = parent = Add($"{prefix}{i + 1}", parent);

        return chain;
    }

    private BusinessOrganization Saved(BusinessOrganization organization)
    {
        organization.SetPrivate(o => o.Key, _nextKey++);
        organization.ClearPostPersistenceActions();
        organization.ClearDomainEvents();
        return organization;
    }
}
