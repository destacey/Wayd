using Wayd.Planning.Application.Risks.Commands;
using Wayd.Common.Domain.Enums.Planning;

namespace Wayd.Web.Api.Models.Planning.Risks;

/// <summary>
/// A new risk for a team or team of teams. The risk starts Open, reported now by the caller.
/// </summary>
public class CreateRiskRequest
{
    /// <summary>Id of the team or team of teams that owns the risk; required.</summary>
    public Guid TeamId { get; set; }

    /// <summary>A short statement of the risk; required, at most 256 characters.</summary>
    public string Summary { get; set; } = default!;

    /// <summary>Optional detail about the risk, at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The ROAM category: 1 Resolved, 2 Owned, 3 Accepted, 4 Mitigated.</summary>
    public int CategoryId { get; set; }

    /// <summary>How much harm the risk would do if it happened: 1 Low, 2 Medium, 3 High.</summary>
    public int ImpactId { get; set; }

    /// <summary>How likely the risk is to happen: 1 Low, 2 Medium, 3 High.</summary>
    public int LikelihoodId { get; set; }

    /// <summary>Optional id of the employee the risk is assigned to.</summary>
    public Guid? AssigneeId { get; set; }

    /// <summary>Optional day the risk is next to be reviewed.</summary>
    public LocalDate? FollowUpDate { get; set; }

    /// <summary>Optional account of what is being done about the risk, at most 1024 characters.</summary>
    public string? Response { get; set; }

    public CreateRiskCommand ToCreateRiskCommand()
    {
        return new CreateRiskCommand(Summary, Description, TeamId, (RiskCategory)CategoryId, (RiskGrade)ImpactId, (RiskGrade)LikelihoodId, AssigneeId, FollowUpDate, Response);
    }
}

public sealed class CreateRiskRequestValidator : CustomValidator<CreateRiskRequest>
{
    public CreateRiskRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.TeamId)
            .NotEmpty();

        RuleFor(r => r.Summary)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(r => r.Description)
            .MaximumLength(1024);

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
