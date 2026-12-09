using Wayd.Common.Application.SystemSettings.Scheduling;
using Wayd.Common.Application.SystemSettings.Scheduling.Commands;

namespace Wayd.Web.Api.Models.Admin.SystemSettings;

/// <summary>The organization-wide scheduling settings to save; a value marked as optional keeps its saved value when omitted.</summary>
public sealed record UpdateSchedulingSettingsRequest
{
    /// <summary>
    /// Days after a sprint's planned start that its commitment is taken when the team does not start it. From 0 to 14.
    /// </summary>
    public int DefaultCommitmentGraceDays { get; set; }

    /// <summary>The days of the week new team operating models work. At least one. Omit to keep the saved value.</summary>
    public List<IsoDayOfWeek>? DefaultWorkingDays { get; set; }

    /// <summary>
    /// The holiday calendar of every team operating model that has none of its own, or null for none.
    /// </summary>
    public Guid? DefaultHolidayCalendarId { get; set; }

    /// <summary>
    /// How many hours a working day has, from 1 to 24, which time away entered in hours is a share of. Omit to keep
    /// the saved value.
    /// </summary>
    public decimal? WorkingDayHours { get; set; }

    public UpdateSchedulingSettingsCommand ToUpdateSchedulingSettingsCommand() =>
        new(DefaultCommitmentGraceDays, DefaultWorkingDays, DefaultHolidayCalendarId, WorkingDayHours);
}

public sealed class UpdateSchedulingSettingsRequestValidator : CustomValidator<UpdateSchedulingSettingsRequest>
{
    public UpdateSchedulingSettingsRequestValidator()
    {
        RuleFor(r => r.DefaultCommitmentGraceDays)
            .InclusiveBetween(0, SchedulingSettingsValidator.MaxCommitmentGraceDays);

        RuleFor(r => r.DefaultWorkingDays)
            .IsWorkingWeek()
            .When(r => r.DefaultWorkingDays is not null);

        RuleFor(r => r.WorkingDayHours)
            .InclusiveBetween(SchedulingSettingsValidator.MinWorkingDayHours, SchedulingSettingsValidator.MaxWorkingDayHours);
    }
}
