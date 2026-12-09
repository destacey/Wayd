using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.StrategicManagement.Domain.Enums;
using NodaTime;

namespace Wayd.StrategicManagement.Domain.Models;

/// <summary>
/// The overarching purpose and direction of the organization.
/// Independent of <see cref="Strategy"/>: an organization can keep either without the other.
/// </summary>
public sealed class Vision : BaseAuditableEntity, IHasIdAndKey
{
    private Vision() { }

    private Vision(string description)
    {
        Description = description;
        State = VisionState.Proposed;
    }

    /// <summary>
    /// The unique auto-generated key of the vision, an alternate key to the Id.
    /// </summary>
    public int Key { get; private init; }

    /// <summary>
    /// A concise statement describing the vision of the organization.
    /// </summary>
    public string Description
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Description)).Trim();
    } = default!;

    /// <summary>
    /// The current lifecycle state of the vision (e.g., Active, Proposed, Archived).
    /// </summary>
    public VisionState State { get; private set; }

    /// <summary>
    /// When the vision was active: null until activated, open-ended until archived.
    /// </summary>
    public FlexibleInstantRange? Dates { get; private set; }

    /// <summary>
    /// Replaces the vision's description; fails once the vision is archived.
    /// </summary>
    public Result Update(string description)
    {
        if (State == VisionState.Archived)
        {
            return Result.Failure("The vision is archived and cannot be updated.");
        }

        Description = description;

        return Result.Success();
    }

    internal Result Activate(Instant startDate)
    {
        if (State != VisionState.Proposed)
        {
            return Result.Failure("The vision must be in the Proposed state to activate it.");
        }

        State = VisionState.Active;
        Dates = new FlexibleInstantRange(startDate);

        return Result.Success();
    }

    internal Result Archive(Instant endDate)
    {
        var canArchiveResult = CanArchive(endDate);
        if (canArchiveResult.IsFailure)
        {
            return canArchiveResult;
        }

        State = VisionState.Archived;
        Dates = new FlexibleInstantRange(Dates!.Start, endDate);

        return Result.Success();
    }

    internal Result CanArchive(Instant endDate)
    {
        if (State != VisionState.Active)
        {
            return Result.Failure("The vision must be in the Active state to archive it.");
        }
        if (endDate < Dates!.Start)
        {
            return Result.Failure("The end date must be on or after the start date.");
        }

        return Result.Success();
    }

    /// <summary>
    /// Creates a vision in the Proposed state.
    /// </summary>
    public static Vision Create(string description)
    {
        return new Vision(description);
    }
}
