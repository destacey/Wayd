using CsvHelper;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Extensions.Organizations;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Extensions;
using Wayd.Organization.Application.Teams.Dtos;

namespace Wayd.Web.Api.Models.Organizations.Teams;

/// <summary>
/// A single CSV row for the unified team import. <c>Type</c> discriminates between a Team and a
/// Team of Teams (case-insensitive: "Team" / "TeamOfTeams"). Both share the same create shape.
/// </summary>
[CsvRecord]
public sealed partial class ImportTeamRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it. Leave a cell blank and the row is known by its position instead, but the
    /// column itself must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>Whether the row is a Team or a TeamOfTeams (case-insensitive). Required.</summary>
    [CsvValues(typeof(TeamType))]
    public string Type { get; set; } = default!;

    /// <summary>The team's name, unique across teams and teams of teams. Required; at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>The team's natural key: 2–10 uppercase letters and numbers, unique across teams.</summary>
    public string Code { get; set; } = default!;

    /// <summary>What the team does; at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The date the team became active.</summary>
    public DateOnly ActiveDate { get; set; }

    /// <summary>Whether the team is currently active.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>When the team was retired. Required when <c>IsActive</c> is <c>false</c>; must be after <c>ActiveDate</c>.</summary>
    public DateOnly? InactiveDate { get; set; }

    /// <summary>
    /// Links to add to the team, separated by semicolons, each written Name|URL — for example
    /// <c>Charter|https://example.com/charter; Team wiki|https://example.com/wiki</c>. A name cannot contain | or ;,
    /// and a ; inside a URL is written %3B. Each URL must be a full http or https address. A malformed entry rejects
    /// the row.
    /// </summary>
    public string? Links { get; set; }

    /// <summary>
    /// The code of the business organization that owns the team. For teams at the top of their hierarchy: a team beneath a
    /// team of teams has that one's owner, and this is kept but unused until it leaves. Blank sets none.
    /// </summary>
    public string? OwnerOrganizationCode { get; set; }

    /// <summary>
    /// The first day it is the owner; blank is <c>ActiveDate</c>. The organization must be in the tree from that day on.
    /// Needs <c>OwnerOrganizationCode</c>.
    /// </summary>
    public DateOnly? OwnerStartsOn { get; set; }

    public ImportTeamDto ToImportTeamDto()
    {
        var teamType = Enum.Parse<TeamType>(Type.Trim(), ignoreCase: true);
        var activeDate = ActiveDate.ToLocalDate();
        var inactiveDate = InactiveDate?.ToLocalDate();

        var ownerCode = string.IsNullOrWhiteSpace(OwnerOrganizationCode) ? null : OwnerOrganizationCode.Trim();

        return new ImportTeamDto(
            teamType, Name, (TeamCode)Code, Description, activeDate, IsActive, inactiveDate, Links, ownerCode, OwnerStartsOn?.ToLocalDate());
    }
}

public sealed class ImportTeamRequestValidator : CustomValidator<ImportTeamRequest>
{
    public ImportTeamRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Type)
            .NotEmpty()
            .Must(t => Enum.TryParse<TeamType>(t.Trim(), ignoreCase: true, out _))
                .WithMessage("Type must be either 'Team' or 'TeamOfTeams'.");

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(t => t.Code)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(10)
            .Must(t => t.IsValidTeamCodeFormat())
                .WithMessage("Invalid code format. Team codes are uppercase letters and numbers only, 2-10 characters.");

        RuleFor(t => t.Description)
            .MaximumLength(1024);

        RuleFor(t => t.ActiveDate)
            .NotEmpty();

        RuleFor(t => t.OwnerStartsOn)
            .Null()
            .When(t => string.IsNullOrWhiteSpace(t.OwnerOrganizationCode))
            .WithMessage("An OwnerStartsOn needs an OwnerOrganizationCode.");

        When(t => !t.IsActive, () =>
        {
            RuleFor(t => t.InactiveDate)
                .NotNull()
                    .WithMessage("An inactive team must have an InactiveDate.")
                .Must((t, inactiveDate) => inactiveDate > t.ActiveDate)
                    .WithMessage("The InactiveDate must be after the ActiveDate.");
        }).Otherwise(() =>
        {
            RuleFor(t => t.InactiveDate)
                .Null()
                    .WithMessage("An active team must not have an InactiveDate.");
        });
    }
}
