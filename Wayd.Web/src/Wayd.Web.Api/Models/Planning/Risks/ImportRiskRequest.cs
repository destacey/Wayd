using CsvHelper;
using Wayd.Common.Application.Interfaces;
using Wayd.Planning.Application.Risks.Dtos;
using Wayd.Common.Extensions;
using Wayd.Common.Domain.Enums.Planning;

namespace Wayd.Web.Api.Models.Planning.Risks;

/// <summary>
/// A single CSV row for the risk import: one row is one risk, open or closed.
/// </summary>
[CsvRecord]
public partial class ImportRiskRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it. Leave a cell blank and the row is known by its position instead, but the
    /// column itself must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>The team the risk belongs to, by id.</summary>
    public Guid TeamId { get; set; }

    /// <summary>A short statement of the risk; required, at most 256 characters.</summary>
    public string Summary { get; set; } = default!;

    /// <summary>Optional detail about the risk, at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>When the risk was reported, in UTC. Must be in the past.</summary>
    public DateTime ReportedOnUtc { get; set; }

    /// <summary>The employee who reported it, by id.</summary>
    public Guid ReportedById { get; set; }

    /// <summary>1 Open, 2 Closed.</summary>
    public int StatusId { get; set; }

    /// <summary>1 Resolved, 2 Owned, 3 Accepted, 4 Mitigated.</summary>
    public int CategoryId { get; set; }

    /// <summary>1 Low, 2 Medium, 3 High.</summary>
    public int ImpactId { get; set; }

    /// <summary>1 Low, 2 Medium, 3 High.</summary>
    public int LikelihoodId { get; set; }

    /// <summary>The employee the risk is assigned to, by id.</summary>
    public Guid? AssigneeId { get; set; }

    /// <summary>Optional day the risk is next to be reviewed.</summary>
    public DateOnly? FollowUpDate { get; set; }

    /// <summary>Optional account of what is being done about the risk, at most 1024 characters.</summary>
    public string? Response { get; set; }

    /// <summary>When the risk closed, in UTC. Required when StatusId is 2 (Closed), and empty otherwise. After ReportedOnUtc and in the past.</summary>
    public DateTime? ClosedDateUtc { get; set; }

    /// <summary>
    /// Links to add to the risk, separated by semicolons, each written Name|URL — for example
    /// <c>Charter|https://example.com/charter; Team wiki|https://example.com/wiki</c>. A name cannot contain | or ;,
    /// and a ; inside a URL is written %3B. Each URL must be a full http or https address. A malformed entry rejects
    /// the row.
    /// </summary>
    public string? Links { get; set; }

    public ImportRiskDto ToImportRiskDto()
    {
        Instant reportedOn = Instant.FromDateTimeUtc(DateTime.SpecifyKind(ReportedOnUtc, DateTimeKind.Utc));
        Instant? closedDate = ClosedDateUtc.HasValue ? Instant.FromDateTimeUtc(DateTime.SpecifyKind(ClosedDateUtc.Value, DateTimeKind.Utc)) : null;
        LocalDate? followUpDate = FollowUpDate?.ToLocalDate();

        return new ImportRiskDto(Summary, Description, TeamId, reportedOn, ReportedById, (RiskStatus)StatusId, (RiskCategory)CategoryId, (RiskGrade)ImpactId, (RiskGrade)LikelihoodId, AssigneeId, followUpDate, Response, closedDate, Links);
    }
}

public sealed class ImportRiskRequestValidator : CustomValidator<ImportRiskRequest>
{
    public ImportRiskRequestValidator(IDateTimeProvider dateTimeProvider)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.TeamId)
            .NotEmpty();

        RuleFor(r => r.Summary)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(r => r.Description)
            .MaximumLength(1024);

        RuleFor(r => r.ReportedOnUtc)
            .NotEmpty()
            .Must(date => date < dateTimeProvider.Now.ToDateTimeUtc())
            .WithMessage("The ReportedOnUtc date must be less than the current UTC date and time.");

        RuleFor(r => r.ReportedById)
            .NotEmpty();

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

        When(r => (RiskStatus)r.StatusId == RiskStatus.Closed,
            () => RuleFor(r => r.ClosedDateUtc)
                .NotEmpty()
                    .WithMessage("The ClosedDateUtc can not be empty if the status is Closed.")
                .Must(date => date < dateTimeProvider.Now.ToDateTimeUtc())
                    .WithMessage("The ClosedDateUtc date must be less than the current UTC date and time.")
                .Must((model, date) => date > model.ReportedOnUtc)
                    .WithMessage("The ClosedDateUtc date must be greater than the ReportedOnUtc date and time."))
            .Otherwise(() => RuleFor(r => r.ClosedDateUtc)
                .Empty()
                    .WithMessage("The ClosedDateUtc must be empty if the status is not Closed."));
    }
}
