using Wayd.ProjectPortfolioManagement.Application.Programs.Commands;
using Wayd.ProjectPortfolioManagement.Application.Programs.Dtos;

namespace Wayd.Web.Api.Models.Ppm.Programs;

/// <summary>Replaces a program's name, description, dates, role assignments and strategic themes. Every field is overwritten: each role list replaces that role's current holders, and an omitted or empty list removes them all. A program cannot be moved to another portfolio here.</summary>
public sealed record UpdateProgramRequest
{
    /// <summary>
    /// The unique identifier of the program.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The name of the program.
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// A detailed description of the program's purpose.
    /// </summary>
    public string Description { get; set; } = default!;

    /// <summary>
    /// The Program start date.
    /// </summary>
    public LocalDate? Start { get; set; }

    /// <summary>
    /// The Program end date.
    /// </summary>
    public LocalDate? End { get; set; }

    /// <summary>
    /// The sponsors of the program.
    /// </summary>
    public List<Guid>? SponsorIds { get; set; } = [];

    /// <summary>
    /// The owners of the program.
    /// </summary>
    public List<Guid>? OwnerIds { get; set; } = [];

    /// <summary>
    /// The managers of the program.
    /// </summary>
    public List<Guid>? ManagerIds { get; set; } = [];

    /// <summary>
    /// The strategic themes to tag the program with, replacing its current set. A theme the program does not carry yet must
    /// be Active (StrategicThemes_GetStrategicThemeOptions lists them); one it already carries is kept whatever its
    /// state, so echoing back a theme archived since it was tagged is accepted.
    /// </summary>
    public List<Guid>? StrategicThemeIds { get; set; } = [];

    public UpdateProgramCommand ToUpdateProgramCommand()
    {
        var dateRange = Start is null || End is null ? null : new LocalDateRange((LocalDate)Start, (LocalDate)End);

        return new UpdateProgramCommand(Id, Name, Description, dateRange, SponsorIds, OwnerIds, ManagerIds, StrategicThemeIds);
    }

    /// <summary>
    /// The update that would leave <paramref name="dto"/> exactly as it is: the record a JSON Patch is applied to.
    /// </summary>
    public static UpdateProgramRequest FromDto(ProgramDetailsDto dto) => new()
    {
        Id = dto.Id,
        Name = dto.Name,
        Description = dto.Description,
        Start = dto.Start,
        End = dto.End,
        SponsorIds = [.. dto.ProgramSponsors.Select(e => e.Id)],
        OwnerIds = [.. dto.ProgramOwners.Select(e => e.Id)],
        ManagerIds = [.. dto.ProgramManagers.Select(e => e.Id)],
        StrategicThemeIds = [.. dto.StrategicThemes.Select(t => t.Id)],
    };
}

public sealed class UpdateProgramRequestValidator : CustomValidator<UpdateProgramRequest>
{
    public UpdateProgramRequestValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(p => p.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(p => p.Description)
            .NotEmpty()
            .MaximumLength(2048);

        RuleFor(p => p)
            .Must(p => (p.Start == null && p.End == null) || (p.Start != null && p.End != null))
            .WithMessage("Start and End must either both be null or both have a value.");

        RuleFor(p => p)
            .Must(p => p.Start == null || p.End == null || p.Start <= p.End)
            .WithMessage("End date must be greater than or equal to start date.");

        RuleFor(x => x.SponsorIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("SponsorIds cannot contain empty GUIDs.");

        RuleFor(x => x.OwnerIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("OwnerIds cannot contain empty GUIDs.");

        RuleFor(x => x.ManagerIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("ManagerIds cannot contain empty GUIDs.");

        RuleFor(p => p.StrategicThemeIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("StrategicThemeIds cannot contain empty GUIDs.");
    }
}
