using Wayd.ProductManagement.Application.IncidentSeveritySets.Commands;

namespace Wayd.Web.Api.Models.ProductManagement.IncidentSeveritySets;

/// <summary>
/// One level in a severity set payload.
/// </summary>
public sealed class IncidentSeveritySetLevelRequest
{
    /// <summary>Existing level id, or omitted when adding a level.</summary>
    public Guid? Id { get; set; }

    /// <summary>The level's name, such as Critical. Required; at most 64 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Hex accent color (e.g. "#E07A4C"). Omitted, it defaults to a color chosen by the level's position.</summary>
    public string? Color { get; set; }
}

/// <summary>Creates a custom incident severity set with its ordered levels.</summary>
public sealed class CreateIncidentSeveritySetRequest
{
    /// <summary>The severity set's name. Required; at most 64 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the severity set is for; at most 512 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The set's levels, most severe first; at least two.</summary>
    public List<IncidentSeveritySetLevelRequest> Levels { get; set; } = [];

    public CreateIncidentSeveritySetCommand ToCommand() =>
        new(
            Name,
            Description,
            Levels.Select(l => new IncidentSeveritySetLevelPayload(null, l.Name, l.Color)).ToList());
}

public sealed class CreateIncidentSeveritySetRequestValidator : CustomValidator<CreateIncidentSeveritySetRequest>
{
    public CreateIncidentSeveritySetRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(64);
        RuleFor(r => r.Description).MaximumLength(512);
        RuleFor(r => r.Levels).NotEmpty().Must(v => v.Count >= 2);
        RuleForEach(r => r.Levels).ChildRules(level =>
        {
            level.RuleFor(l => l.Name).NotEmpty().MaximumLength(64);
            level.RuleFor(l => l.Color).MaximumLength(9);
        });
    }
}

/// <summary>Replaces a custom severity set's name, description and full ordered level list. System sets cannot be changed.</summary>
public sealed class UpdateIncidentSeveritySetRequest
{
    /// <summary>The severity set's id; must match the id in the route.</summary>
    public Guid Id { get; set; }

    /// <summary>The severity set's name. Required; at most 64 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the severity set is for; at most 512 characters. Omitting it clears the description.</summary>
    public string? Description { get; set; }

    /// <summary>The complete level list, most severe first; at least two. Send an existing level's <c>id</c> to keep it; an existing level left out is removed unless an incident still uses it.</summary>
    public List<IncidentSeveritySetLevelRequest> Levels { get; set; } = [];

    public UpdateIncidentSeveritySetCommand ToCommand() =>
        new(
            Id,
            Name,
            Description,
            Levels.Select(l => new IncidentSeveritySetLevelPayload(l.Id, l.Name, l.Color)).ToList());
}

public sealed class UpdateIncidentSeveritySetRequestValidator : CustomValidator<UpdateIncidentSeveritySetRequest>
{
    public UpdateIncidentSeveritySetRequestValidator()
    {
        RuleFor(r => r.Id).NotEmpty();
        RuleFor(r => r.Name).NotEmpty().MaximumLength(64);
        RuleFor(r => r.Description).MaximumLength(512);
        RuleFor(r => r.Levels).NotEmpty().Must(v => v.Count >= 2);
        RuleForEach(r => r.Levels).ChildRules(level =>
        {
            level.RuleFor(l => l.Name).NotEmpty().MaximumLength(64);
            level.RuleFor(l => l.Color).MaximumLength(9);
        });
    }
}

/// <summary>Activates or deactivates a custom severity set. The selected set and system sets cannot be deactivated.</summary>
public sealed class SetIncidentSeveritySetActiveStatusRequest
{
    /// <summary>The severity set's id; must match the id in the route.</summary>
    public Guid Id { get; set; }

    /// <summary>True to activate the set, false to deactivate it.</summary>
    public bool IsActive { get; set; }

    public SetIncidentSeveritySetActiveStatusCommand ToCommand() => new(Id, IsActive);
}

/// <summary>Selects the severity set whose levels are offered when opening an incident. Incidents already open keep their level.</summary>
public sealed class SelectIncidentSeveritySetRequest
{
    /// <summary>Id of the severity set to select. Required.</summary>
    public Guid SeveritySetId { get; set; }

    public SelectIncidentSeveritySetCommand ToCommand() => new(SeveritySetId);
}

public sealed class SelectIncidentSeveritySetRequestValidator : CustomValidator<SelectIncidentSeveritySetRequest>
{
    public SelectIncidentSeveritySetRequestValidator()
    {
        RuleFor(r => r.SeveritySetId).NotEmpty();
    }
}
