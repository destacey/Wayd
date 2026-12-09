using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.StrategicManagement.Domain.Enums;

namespace Wayd.StrategicManagement.Domain.Models;

/// <summary>
/// A strategic plan or initiative to achieve organizational goals.
/// </summary>
public sealed class Strategy : BaseAuditableEntity, IHasIdAndKey
{
    private Strategy() { }

    private Strategy(string name, string? description, StrategyStatus status, FlexibleDateRange? dates)
    {
        Name = name;
        Description = description;
        Status = status;
        Dates = dates;
    }

    /// <summary>
    /// The unique auto-generated key of the strategy, an alternate key to the Id.
    /// </summary>
    public int Key { get; private init; }

    /// <summary>
    /// The concise statement describing the strategy and its purpose or focus area.
    /// </summary>
    public string Name
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    } = default!;

    /// <summary>
    /// A detailed description of the strategy.
    /// </summary>
    public string? Description
    {
        get;
        private set => field = value.NullIfWhiteSpacePlusTrim();
    }

    /// <summary>
    /// The current status of the strategy (e.g., Draft, Active, Completed, Archived).
    /// </summary>
    public StrategyStatus Status { get; private set; }

    // TODO: enforce dates by status: Active needs a start date, Completed an end date.

    /// <summary>
    /// The start and end dates of when the strategy was active.
    /// </summary>
    public FlexibleDateRange? Dates { get; private set; }

    /// <summary>
    /// Replaces the strategy's name, description, status and dates. Applies no status rules and raises no event.
    /// </summary>
    public Result Update(string name, string description, StrategyStatus status, FlexibleDateRange? dates)
    {
        Name = name;
        Description = description;
        Status = status;
        Dates = dates;

        return Result.Success();
    }

    /// <summary>
    /// Creates a strategy with the given values.
    /// </summary>
    public static Strategy Create(string name, string? description, StrategyStatus status, FlexibleDateRange? dates)
    {
        return new Strategy(name, description, status, dates);
    }
}
