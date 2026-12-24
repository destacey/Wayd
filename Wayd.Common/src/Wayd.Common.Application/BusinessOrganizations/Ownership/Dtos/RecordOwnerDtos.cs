using System.ComponentModel.DataAnnotations;
using Wayd.Common.Application.BusinessOrganizations.Dtos;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership.Dtos;

/// <summary>Which business organization owns a record on a day, and the owners set for the record itself.</summary>
public sealed record RecordOwnerDetailsDto
{
    /// <summary>The record's name.</summary>
    [Required]
    public required string Name { get; init; }

    /// <summary>The day `owner` and `isInherited` are for.</summary>
    [Required]
    public required LocalDate AsAt { get; init; }

    /// <summary>The business organization that owns the record that day.</summary>
    [Required]
    public required BusinessOrganizationReferenceDto Owner { get; init; }

    /// <summary>
    /// The record the owner is set on: this one, or the one above it that it inherits from. Null when no owner is set, and
    /// the root of the tree is the owner.
    /// </summary>
    public RecordOwnerSourceDto? SetOn { get; init; }

    /// <summary>Whether the record has a parent that day, and so has its parent's owner whatever is set on it.</summary>
    [Required]
    public required bool IsInherited { get; init; }

    /// <summary>Whether you may set the record's owner.</summary>
    [Required]
    public required bool CanAssign { get; init; }

    /// <summary>
    /// The owners set on this record, past and planned, in date order without gaps. Each counts only on days the record has
    /// no parent. Empty when none was ever set.
    /// </summary>
    [Required]
    public required IReadOnlyList<RecordOwnerPeriodDto> Periods { get; init; }
}

/// <summary>The record an owner is set on.</summary>
/// <param name="SubjectType">Its registered subject type, such as `organization.team`.</param>
/// <param name="SubjectId">Its id.</param>
/// <param name="Name">Its name; null when you cannot read it.</param>
public sealed record RecordOwnerSourceDto(string SubjectType, Guid SubjectId, string? Name);

/// <summary>The days a business organization is set as a record's owner.</summary>
/// <param name="Id">The period's id, which correcting it takes.</param>
/// <param name="Organization">The owner.</param>
/// <param name="Start">The first day.</param>
/// <param name="End">The last day, inclusive; null when none is planned.</param>
public sealed record RecordOwnerPeriodDto(Guid Id, BusinessOrganizationReferenceDto Organization, LocalDate Start, LocalDate? End);
