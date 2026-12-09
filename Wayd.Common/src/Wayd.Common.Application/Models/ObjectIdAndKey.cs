namespace Wayd.Common.Application.Models;

/// <summary>The id and key of a record just created. Returned by create endpoints.</summary>
/// <param name="Id">The new record's id.</param>
/// <param name="Key">The new record's numeric key, unique among records of its type.</param>
public sealed record ObjectIdAndKey(Guid Id, int Key);
