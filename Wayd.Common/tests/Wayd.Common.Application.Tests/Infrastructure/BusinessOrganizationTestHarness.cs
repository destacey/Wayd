using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Infrastructure;

namespace Wayd.Common.Application.Tests.Infrastructure;

/// <summary>
/// The pieces every business organization handler test wires the same way: a fake context holding a small tree, a
/// signed-in caller, and a clock and system time zone in which today is <see cref="Today"/>.
/// </summary>
public sealed class BusinessOrganizationTestHarness
{
    /// <summary>The day it is in the system time zone, which is the day before the UTC one.</summary>
    public static readonly LocalDate Today = new(2026, 6, 15);

    public BusinessOrganizationTestHarness()
    {
        Emea = Tree.Add("EMEA");
        Apac = Tree.Add("APAC");
        Sales = Tree.Add("SALES", Emea);
        DbContext.AddOrganizations(Tree.Root, Emea, Apac, Sales);
        CurrentUser.Setup(u => u.GetUserId()).Returns("user-1");
        Scope = new BusinessOrganizationCommandScope(DbContext, CurrentUser.Object, DateTimeProvider);
    }

    public FakeBusinessOrganizationsDbContext DbContext { get; } = new();

    public BusinessTree Tree { get; } = new();

    public BusinessOrganization Root => Tree.Root;

    /// <summary>Beneath the root.</summary>
    public BusinessOrganization Emea { get; }

    /// <summary>Beneath the root, with nothing beneath it.</summary>
    public BusinessOrganization Apac { get; }

    /// <summary>Beneath <see cref="Emea"/>.</summary>
    public BusinessOrganization Sales { get; }

    public Mock<ICurrentUser> CurrentUser { get; } = new();

    public TestingDateTimeProvider DateTimeProvider { get; } = new(new FakeClock(Instant.FromUtc(2026, 6, 16, 2, 0)));

    public TestingSystemCalendar SystemCalendar => new(DateTimeProvider, "America/Chicago");

    public BusinessOrganizationCommandScope Scope { get; }

    /// <summary>Adds an organization to the tree and the context.</summary>
    public BusinessOrganization Add(string code, BusinessOrganization? parent = null, LocalDate? start = null, LocalDate? end = null)
    {
        var organization = Tree.Add(code, parent, start, end);
        DbContext.AddOrganizations(organization);
        return organization;
    }

    /// <summary>Adds a level label last in the list.</summary>
    public BusinessOrganizationLevelLabel AddLabel(string name, bool isActive = true)
    {
        var label = BusinessOrganizationLevelLabel.Create(name, null, DbContext.BusinessOrganizationLevelLabels.Count(), EventActor.System, BusinessTree.Now).Value;
        if (!isActive)
            label.Deactivate(EventActor.System, BusinessTree.Now);
        label.ClearDomainEvents();
        DbContext.AddLevelLabels(label);
        return label;
    }
}
