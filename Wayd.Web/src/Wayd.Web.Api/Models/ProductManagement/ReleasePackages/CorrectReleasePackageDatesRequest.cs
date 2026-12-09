namespace Wayd.Web.Api.Models.ProductManagement.ReleasePackages;

/// <summary>
/// Corrects a package's recorded target date and released moment.
/// </summary>
/// <remarks>
/// Both are sent, so an omitted target date is cleared. The released moment can be changed on a released
/// package but not cleared, and cannot be added to one that has not been released.
/// </remarks>
public sealed record CorrectReleasePackageDatesRequest
{
    /// <summary>When the package is expected to ship, as a calendar date (yyyy-MM-dd). Omitting it clears the target date.</summary>
    public LocalDate? TargetDate { get; set; }

    /// <summary>When the package shipped, as an instant with its offset (copy the pipeline's timestamp as-is). Can be changed on a released package but not cleared, and cannot be set on one that has not been released.</summary>
    public Instant? ReleasedAt { get; set; }

    /// <summary>The released day, read as 12:00 in the system time zone.</summary>
    [Obsolete("Use ReleasedAt. Removed in a future release.")]
    public LocalDate? ReleasedDate { get; set; }

#pragma warning disable CS0618 // Reading the deprecated field is how it keeps working.
    public bool UsesLegacyDates() => ReleasedDate is not null;

    public Instant? ResolveReleasedAt(DateTimeZone zone) =>
        ReleasedAt ?? LegacyDeliveryDates.ToInstant(ReleasedDate, zone);
#pragma warning restore CS0618
}

public sealed class CorrectReleasePackageDatesRequestValidator : CustomValidator<CorrectReleasePackageDatesRequest>
{
    public CorrectReleasePackageDatesRequestValidator()
    {
#pragma warning disable CS0618
        RuleFor(r => r)
            .Must(r => r.ReleasedAt is null || r.ReleasedDate is null)
                .WithMessage("Send ReleasedAt or the deprecated ReleasedDate, not both.");
#pragma warning restore CS0618
    }
}