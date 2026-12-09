using Wayd.Planning.Application.Risks.Commands;
using Wayd.Common.Domain.Enums.Planning;

namespace Wayd.Web.Api.Models.Planning.Risks;

/// <summary>
/// The full replacement values for a risk: every field is set from the body, so an omitted description,
/// assignee, follow-up date or response is cleared.
/// </summary>
public class UpdateRiskRequest
{
    /// <summary>The risk's id; must match the id in the path.</summary>
    public Guid RiskId { get; set; }

    /// <summary>Id of the risk's current owning team; a risk cannot be moved to another team.</summary>
    public Guid TeamId { get; set; }

    /// <summary>A short statement of the risk; required, at most 256 characters.</summary>
    public string Summary { get; set; } = default!;

    /// <summary>Detail about the risk, at most 1024 characters; null clears it.</summary>
    public string? Description { get; set; }

    /// <summary>1 Open or 2 Closed. Closing stamps the closed date and reopening clears it.</summary>
    public int StatusId { get; set; }

    /// <summary>The ROAM category: 1 Resolved, 2 Owned, 3 Accepted, 4 Mitigated.</summary>
    public int CategoryId { get; set; }

    /// <summary>How much harm the risk would do if it happened: 1 Low, 2 Medium, 3 High.</summary>
    public int ImpactId { get; set; }

    /// <summary>How likely the risk is to happen: 1 Low, 2 Medium, 3 High.</summary>
    public int LikelihoodId { get; set; }

    /// <summary>Id of the employee the risk is assigned to; null clears it.</summary>
    public Guid? AssigneeId { get; set; }

    /// <summary>Day the risk is next to be reviewed; null clears it.</summary>
    public LocalDate? FollowUpDate { get; set; }

    /// <summary>What is being done about the risk, at most 1024 characters; null clears it.</summary>
    public string? Response { get; set; }

    public UpdateRiskCommand ToUpdateRiskCommand()
    {
        return new UpdateRiskCommand(RiskId, Summary, Description, TeamId, (RiskStatus)StatusId, (RiskCategory)CategoryId, (RiskGrade)ImpactId, (RiskGrade)LikelihoodId, AssigneeId, FollowUpDate, Response);
    }
}

public sealed class UpdateRiskRequestValidator : CustomValidator<UpdateRiskRequest>
{
    public UpdateRiskRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.TeamId)
            .NotEmpty();

        RuleFor(r => r.Summary)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(r => r.Description)
            .MaximumLength(1024);

        RuleFor(r => (RiskStatus)r.StatusId)
            .IsInEnum()
            .WithMessage("A valid status must be selected.");

        RuleFor(r => (RiskCategory)r.CategoryId)
            .IsInEnum()
            .WithMessage("A valid category must be selected.");

        RuleFor(r => (RiskGrade)r.ImpactId)
            .IsInEnum()
            .WithMessage("A valid impact must be selected.");

        RuleFor(r => (RiskGrade)r.LikelihoodId)
            .IsInEnum()
            .WithMessage("A valid likelihood must be selected.");

        RuleFor(r => r.Response)
            .MaximumLength(1024);
    }
}
