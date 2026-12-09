using Wayd.ProductManagement.Application.Releases.Commands;
using Wayd.ProductManagement.Application.Releases.Dtos;

namespace Wayd.Web.Api.Models.ProductManagement.Releases;

/// <summary>
/// Plans a release — drafts an announcement, before it carries anything.
/// </summary>
public sealed record PlanReleaseRequest
{
    /// <summary>
    /// The product to announce under. Optional, and typically a product line rather than a leaf: a
    /// release spanning product lines leaves this empty.
    /// </summary>
    public Guid? ProductId { get; set; }

    /// <summary>
    /// The release as your organization announces it — 2026.07, Spring Release, R4.
    /// Free text, never parsed: nothing sorts or compares it.
    /// </summary>
    public string Version { get; set; } = default!;

    /// <summary>
    /// An optional human name, where a team gives one.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// When the release is expected to be announced.
    /// </summary>
    public LocalDate? TargetDate { get; set; }

    /// <summary>
    /// A manual ordering override, for the rare case where chronology misleads.
    /// </summary>
    public long? Sequence { get; set; }

    public PlanReleaseCommand ToPlanReleaseCommand() =>
        new(ProductId, Version, Name, TargetDate, Sequence);
}

public sealed class PlanReleaseRequestValidator : CustomValidator<PlanReleaseRequest>
{
    public PlanReleaseRequestValidator()
    {
        RuleFor(r => r.Version)
            .NotEmpty()
            .MaximumLength(64);

        RuleFor(r => r.Name)
            .MaximumLength(128);
    }
}

/// <summary>
/// A whole-record update of a release's descriptive fields.
/// </summary>
/// <remarks>
/// Dates and contents move through their own endpoints: announcing is a status transition with rules,
/// and the contents are a set with a double-count rule, neither of which is a field to overwrite.
/// </remarks>
public sealed record UpdateReleaseRequest
{
    /// <summary>
    /// The unique identifier of the release.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The release's own version label. Free text, never parsed.
    /// </summary>
    public string Version { get; set; } = default!;

    /// <summary>
    /// An optional human name. Cleared when omitted.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Product notes, written for customers. Cleared when omitted.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// The product to announce under. Cleared when omitted, which makes the release span product lines.
    /// </summary>
    public Guid? ProductId { get; set; }

    /// <summary>
    /// A manual ordering override. Cleared when omitted.
    /// </summary>
    public long? Sequence { get; set; }

    public UpdateReleaseDetailsCommand ToUpdateReleaseDetailsCommand() =>
        new(Id, Version, Name, Notes, ProductId, Sequence);
}

public sealed class UpdateReleaseRequestValidator : CustomValidator<UpdateReleaseRequest>
{
    public UpdateReleaseRequestValidator()
    {
        RuleFor(r => r.Id)
            .NotEmpty();

        RuleFor(r => r.Version)
            .NotEmpty()
            .MaximumLength(64);

        RuleFor(r => r.Name)
            .MaximumLength(128);

        RuleFor(r => r.Notes)
            .MaximumLength(4000);
    }
}

/// <summary>
/// Replaces everything a release announces — the packages it shipped and the versions it carries
/// directly.
/// </summary>
/// <remarks>
/// Whole-set replacement: anything left out is removed from the release, and both lists empty clears
/// it. Both routes are sent together because a version may be announced only once — sending them
/// separately would judge that rule against half of the intended result.
/// </remarks>
public sealed record SetReleaseContentsRequest
{
    /// <summary>
    /// The versions this release carries directly, outside any package.
    /// </summary>
    public List<Guid> VersionIds { get; set; } = [];

    /// <summary>
    /// The packages this release shipped.
    /// </summary>
    public List<Guid> PackageIds { get; set; } = [];

    /// <summary>
    /// The contents <paramref name="dto"/> announces now: the record a JSON Patch is applied to.
    /// </summary>
    public static SetReleaseContentsRequest FromDto(ReleaseDto dto) => new()
    {
        VersionIds = [.. dto.Versions.Select(v => v.Version.Id)],
        PackageIds = [.. dto.Packages.Select(p => p.Package.Id)],
    };
}

/// <summary>
/// Rejects an empty id in either list, so a malformed patch fails validation rather than in the domain.
/// </summary>
public sealed class SetReleaseContentsRequestValidator : CustomValidator<SetReleaseContentsRequest>
{
    public SetReleaseContentsRequestValidator()
    {
        RuleFor(r => r.VersionIds)
            .NotNull()
            .Must(ids => ids is null || ids.All(id => id != Guid.Empty))
            .WithMessage("VersionIds cannot contain empty GUIDs.");

        RuleFor(r => r.PackageIds)
            .NotNull()
            .Must(ids => ids is null || ids.All(id => id != Guid.Empty))
            .WithMessage("PackageIds cannot contain empty GUIDs.");
    }
}

/// <summary>
/// Moves or clears a release's target date.
/// </summary>
public sealed record MoveReleaseTargetDateRequest
{
    /// <summary>The new date the release is expected to be announced, as a calendar date (yyyy-MM-dd). Omitting it records that the release is no longer targeted. Refused on a released or withdrawn release.</summary>
    public LocalDate? TargetDate { get; set; }
}

/// <summary>
/// Corrects a release's recorded target and released dates.
/// </summary>
/// <remarks>
/// Both are sent, so an omitted target date is cleared. The released date cannot be cleared — revert
/// the release instead.
/// </remarks>
public sealed record CorrectReleaseDatesRequest
{
    /// <summary>The corrected target date, as a calendar date (yyyy-MM-dd). Omitting it clears the target date.</summary>
    public LocalDate? TargetDate { get; set; }

    /// <summary>The corrected day the release was announced, as a calendar date (yyyy-MM-dd). Can be added or changed but not cleared once set; revert the release instead.</summary>
    public LocalDate? ReleasedDate { get; set; }
}

/// <summary>
/// Records that a release was announced to customers.
/// </summary>
public sealed record MarkReleaseReleasedRequest
{
    /// <summary>The day the release was announced to customers, as a calendar date (yyyy-MM-dd). Often later than the day its contents shipped.</summary>
    public LocalDate ReleasedDate { get; set; }
}

/// <summary>
/// Retracts a release after it was announced.
/// </summary>
public sealed record WithdrawReleaseRequest
{
    /// <summary>
    /// Why it was retracted. Optional — recorded on the status transition where given.
    /// </summary>
    public string? Reason { get; set; }
}

public sealed class WithdrawReleaseRequestValidator : CustomValidator<WithdrawReleaseRequest>
{
    public WithdrawReleaseRequestValidator()
    {
        RuleFor(r => r.Reason)
            .MaximumLength(1024);
    }
}

/// <summary>
/// Records that a release marked as announced was not in fact announced.
/// </summary>
public sealed record RevertReleaseRequest
{
    /// <summary>
    /// Why the release was reverted. Required, unlike a withdrawal's reason: this
    /// contradicts what the append-only history already asserts, so the record has to say why.
    /// </summary>
    public string Reason { get; set; } = default!;
}

public sealed class RevertReleaseRequestValidator : CustomValidator<RevertReleaseRequest>
{
    public RevertReleaseRequestValidator()
    {
        RuleFor(r => r.Reason)
            .NotEmpty()
            .MaximumLength(1024);
    }
}
