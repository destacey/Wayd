using System.Reflection;
using Wayd.Common.Domain.Enums.DemandManagement;
using Wayd.Common.Domain.Events.DemandManagement;
using Wayd.Common.Domain.Scoring;
using Wayd.DemandManagement.Domain.Models;
using Wayd.DemandManagement.Domain.Models.Estimation;
using Wayd.TestData.Core;

namespace Wayd.DemandManagement.Domain.Tests.Data;

public sealed class IntakeDeskFaker : PrivateConstructorFaker<IntakeDesk>
{
    public IntakeDeskFaker()
    {
        RuleFor(x => x.Id, f => f.Random.Guid());
        RuleFor(x => x.Key, f => f.Random.Int(1, 10000));
        RuleFor(x => x.Name, f => $"{f.PickRandom("Product delivery", "IT", "Data", "Security")} {f.IndexGlobal}");
        RuleFor(x => x.Description, f => f.Lorem.Sentence());
        RuleFor(x => x.Visibility, IntakeDeskVisibility.Open);
        RuleFor(x => x.IsRequesterSelectable, true);
        RuleFor(x => x.IsOpen, true);
        RuleFor(x => x.RequesterMayAddParticipants, true);
    }
}

public static class IntakeDeskFakerExtensions
{
    private static readonly FieldInfo MembersField =
        typeof(IntakeDesk).GetField("_members", BindingFlags.Instance | BindingFlags.NonPublic)!;

    public static IntakeDeskFaker WithId(this IntakeDeskFaker faker, Guid id)
    {
        faker.RuleFor(x => x.Id, id);

        return faker;
    }

    public static IntakeDeskFaker WithKey(this IntakeDeskFaker faker, int key)
    {
        faker.RuleFor(x => x.Key, key);

        return faker;
    }

    public static IntakeDeskFaker WithName(this IntakeDeskFaker faker, string name)
    {
        faker.RuleFor(x => x.Name, name);

        return faker;
    }

    public static IntakeDeskFaker WithVisibility(this IntakeDeskFaker faker, IntakeDeskVisibility visibility)
    {
        faker.RuleFor(x => x.Visibility, visibility);

        return faker;
    }

    public static IntakeDeskFaker WithIsRequesterSelectable(this IntakeDeskFaker faker, bool isRequesterSelectable)
    {
        faker.RuleFor(x => x.IsRequesterSelectable, isRequesterSelectable);

        return faker;
    }

    public static IntakeDeskFaker WithIsOpen(this IntakeDeskFaker faker, bool isOpen)
    {
        faker.RuleFor(x => x.IsOpen, isOpen);

        return faker;
    }

    public static IntakeDeskFaker WithAllowsFreeTags(this IntakeDeskFaker faker, bool allowsFreeTags)
    {
        faker.RuleFor(x => x.AllowsFreeTags, allowsFreeTags);

        return faker;
    }

    public static IntakeDeskFaker WithRequesterMayAddParticipants(this IntakeDeskFaker faker, bool requesterMayAddParticipants)
    {
        faker.RuleFor(x => x.RequesterMayAddParticipants, requesterMayAddParticipants);

        return faker;
    }

    /// <summary>
    /// Names the employees on the desk with their roles, replacing any members it had.
    /// </summary>
    /// <remarks>
    /// Set through the backing list, so a test can arrange a desk's members without raising the event that
    /// <c>ChangeMembers</c> would.
    /// </remarks>
    public static IntakeDeskFaker WithMembers(this IntakeDeskFaker faker, params IntakeDeskMemberDetails[] members) =>
        faker.WithMembersAndTriagers(members, triagers: []);

    /// <summary>
    /// Names the employees on the desk with their roles, replacing any members it had, and makes those in
    /// <paramref name="triagers"/> its triagers.
    /// </summary>
    /// <remarks>One finisher sets both, because a faker keeps only the last one it is given.</remarks>
    public static IntakeDeskFaker WithMembersAndTriagers(this IntakeDeskFaker faker, IntakeDeskMemberDetails[] members, Guid[] triagers)
    {
        faker.FinishWith((_, desk) =>
        {
            var list = (List<IntakeDeskMember>)MembersField.GetValue(desk)!;
            list.Clear();
            list.AddRange(members.Select(m => new IntakeDeskMember(desk.Id, m.EmployeeId, m.Role, triagers.Contains(m.EmployeeId))));
        });

        return faker;
    }

    /// <summary>
    /// Scores the desk's requests with the model.
    /// </summary>
    public static IntakeDeskFaker WithScoringModel(this IntakeDeskFaker faker, ScoringModelFamily scoringModel)
    {
        faker.RuleFor(x => x.ScoringModelFamilyId, scoringModel.Id);

        return faker;
    }

    /// <summary>
    /// Scores the desk's requests with the model <paramref name="version"/> belongs to.
    /// </summary>
    public static IntakeDeskFaker WithScoringModel(this IntakeDeskFaker faker, ScoringModel version)
        => faker.WithScoringModel(version.RequireFamily());

    /// <summary>A desk pinned to <paramref name="version"/>.</summary>
    public static IntakeDeskFaker WithEstimationScaleVersion(this IntakeDeskFaker faker, DemandEstimationScaleVersion version)
    {
        faker.RuleFor(x => x.EstimationScaleVersionId, version.Id);

        return faker;
    }

    /// <summary>
    /// Names the employees on the desk as agents, replacing any members it had.
    /// </summary>
    public static IntakeDeskFaker WithAgents(this IntakeDeskFaker faker, params Guid[] employeeIds) =>
        faker.WithMembers([.. employeeIds.Select(id => new IntakeDeskMemberDetails(id, IntakeDeskRole.Agent))]);
}
