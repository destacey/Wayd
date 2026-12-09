namespace Wayd.Common.Application.Models;

/// <summary>
/// One value of a fixed set of options, with its display metadata. Returned by lookup endpoints that list such a set.
/// </summary>
public record CommonEnumDto
{
    /// <summary>Numeric code of the value.</summary>
    public int Id { get; set; }

    /// <summary>Display name of the value.</summary>
    public string Name { get; set; } = "Unknown Name";

    /// <summary>What the value means; null when none is defined.</summary>
    public string? Description { get; set; }

    /// <summary>Position of the value in the set, for sorting.</summary>
    public int Order { get; set; }

    public static List<TType> GetValues<TEnum, TType>() where TEnum : struct, Enum where TType : CommonEnumDto, new()
    {
        return Enum.GetValues<TEnum>().Select(v => new TType
        {
            Id = (int)(object)v,
            Name = v.GetDisplayName(),
            Description = v.GetDisplayDescription(),
            Order = v.GetDisplayOrder()
        }).ToList();
    }
}

/// <summary>
/// One value of a closed set of options, carrying the stable <c>code</c> that endpoints
/// filtering on the set accept.
/// </summary>
/// <remarks>
/// Callers filter by the code rather than <see cref="CommonEnumDto.Id"/>, so the set can be
/// reordered or renumbered without breaking them.
/// </remarks>
public record CommonEnumDto<TEnum> : CommonEnumDto where TEnum : struct, Enum
{
    /// <summary>The value's stable name, as filters on this set accept it.</summary>
    public TEnum Code { get; set; }

    /// <summary>Lists every value of <typeparamref name="TEnum"/> with its display metadata.</summary>
    public static List<TType> GetValues<TType>() where TType : CommonEnumDto<TEnum>, new()
    {
        return Enum.GetValues<TEnum>().Select(v => new TType
        {
            Id = (int)(object)v,
            Code = v,
            Name = v.GetDisplayName(),
            Description = v.GetDisplayDescription(),
            Order = v.GetDisplayOrder()
        }).ToList();
    }
}