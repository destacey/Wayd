using Wayd.Common.Application.BusinessOrganizations.Ownership.Commands;

namespace Wayd.Web.Api.Models.BusinessOrganizations;

/// <summary>Gives a record another owning business organization from a day.</summary>
public sealed record ChangeRecordOwnerRequest
{
    /// <summary>The id of the new owner.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The first day it is the owner, as `YYYY-MM-DD`, past or future.</summary>
    public LocalDate EffectiveOn { get; set; }

    /// <summary>
    /// The last day it is the owner, after which the owner it replaced is again; null when it stays the owner. Needed for an
    /// organization that has an end.
    /// </summary>
    public LocalDate? LastDay { get; set; }

    public ChangeRecordOwnerCommand ToChangeRecordOwnerCommand(string subjectType, Guid subjectId) =>
        new(subjectType, subjectId, OrganizationId, EffectiveOn, LastDay);
}

public sealed class ChangeRecordOwnerRequestValidator : CustomValidator<ChangeRecordOwnerRequest>
{
    public ChangeRecordOwnerRequestValidator()
    {
        RuleFor(r => r.OrganizationId).NotEmpty();
        RuleFor(r => r.EffectiveOn).NotEmpty();
        RuleFor(r => r.LastDay).GreaterThanOrEqualTo(r => r.EffectiveOn);
    }
}

/// <summary>What a mistaken owner period should have said.</summary>
public sealed record CorrectRecordOwnerPeriodRequest
{
    /// <summary>The id of the owner the period should name.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The day the period should start, as `YYYY-MM-DD`. Ignored when it is given the owner of the period before.</summary>
    public LocalDate Start { get; set; }

    public CorrectRecordOwnerPeriodCommand ToCorrectRecordOwnerPeriodCommand(string subjectType, Guid subjectId, Guid periodId) =>
        new(subjectType, subjectId, periodId, OrganizationId, Start);
}

public sealed class CorrectRecordOwnerPeriodRequestValidator : CustomValidator<CorrectRecordOwnerPeriodRequest>
{
    public CorrectRecordOwnerPeriodRequestValidator()
    {
        RuleFor(r => r.OrganizationId).NotEmpty();
        RuleFor(r => r.Start).NotEmpty();
    }
}
