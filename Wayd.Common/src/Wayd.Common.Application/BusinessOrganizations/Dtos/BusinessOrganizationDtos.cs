using System.ComponentModel.DataAnnotations;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Dtos;

/// <summary>A name the organization gives a level of the business tree, such as Division.</summary>
/// <param name="Id">The label's id.</param>
/// <param name="Name">What the label is called.</param>
/// <param name="Description">What it is for.</param>
/// <param name="Order">Its position in the list, lowest first.</param>
/// <param name="IsActive">Whether it is offered to organizations that do not have it.</param>
/// <param name="OrganizationCount">How many business organizations have it, ended ones included.</param>
public sealed record BusinessOrganizationLevelLabelDto(Guid Id, string Name, string? Description, int Order, bool IsActive, int OrganizationCount);

/// <summary>A business organization as another one names it.</summary>
/// <param name="Id">The organization's id.</param>
/// <param name="Key">Its number, used in its URL.</param>
/// <param name="Code">Its short code.</param>
/// <param name="Name">What it is called.</param>
public sealed record BusinessOrganizationReferenceDto(Guid Id, int Key, string Code, string Name)
{
    internal static BusinessOrganizationReferenceDto From(BusinessOrganization organization) =>
        new(organization.Id, organization.Key, organization.Code, organization.Name);
}

/// <summary>One business organization in a list, as it stands today.</summary>
public sealed record BusinessOrganizationListDto
{
    /// <summary>The organization's id.</summary>
    [Required]
    public required Guid Id { get; init; }

    /// <summary>Its number, used in its URL.</summary>
    [Required]
    public required int Key { get; init; }

    /// <summary>Its short code.</summary>
    [Required]
    public required string Code { get; init; }

    /// <summary>What it is called.</summary>
    [Required]
    public required string Name { get; init; }

    /// <summary>The name of its level label, such as Division; null when it has none.</summary>
    public string? LevelLabel { get; init; }

    /// <summary>Whether it is the top of the tree.</summary>
    [Required]
    public required bool IsRoot { get; init; }

    /// <summary>Whether it is planned, active or ended today.</summary>
    [Required]
    public required BusinessOrganizationState State { get; init; }

    /// <summary>The organization it is beneath today; null for the root and when it is not in the tree today.</summary>
    public BusinessOrganizationReferenceDto? Parent { get; init; }

    /// <summary>The first day it is in the tree; null for the root, which always is.</summary>
    public LocalDate? StartsOn { get; init; }

    /// <summary>The last day it is in the tree; null when it has no end.</summary>
    public LocalDate? EndsOn { get; init; }
}

/// <summary>The tree of business organizations on one day.</summary>
/// <param name="AsAt">The day the tree is shown on.</param>
/// <param name="MaxLevels">The most levels the tree can have, counting the root.</param>
/// <param name="Organizations">Every organization in the tree that day, each parent before its children and children by name.</param>
public sealed record BusinessOrganizationTreeDto(LocalDate AsAt, int MaxLevels, IReadOnlyList<BusinessOrganizationTreeNodeDto> Organizations);

/// <summary>One organization's place in the tree on a day.</summary>
/// <param name="Id">The organization's id.</param>
/// <param name="Key">Its number, used in its URL.</param>
/// <param name="Code">Its short code.</param>
/// <param name="Name">What it is called.</param>
/// <param name="LevelLabel">The name of its level label, such as Division; null when it has none.</param>
/// <param name="ParentId">The organization it is beneath that day; null for the root.</param>
/// <param name="Level">How deep it sits that day, the root being 1.</param>
public sealed record BusinessOrganizationTreeNodeDto(Guid Id, int Key, string Code, string Name, string? LevelLabel, Guid? ParentId, int Level);

/// <summary>The days a business organization is beneath one parent.</summary>
/// <param name="Id">The period's id, which correcting it or canceling the move that opened it takes.</param>
/// <param name="Parent">The parent.</param>
/// <param name="Start">The first day beneath the parent.</param>
/// <param name="End">The last day beneath the parent, inclusive; null when none is planned.</param>
public sealed record BusinessOrganizationParentPeriodDto(Guid Id, BusinessOrganizationReferenceDto Parent, LocalDate Start, LocalDate? End);

/// <summary>One business organization in full, with its place in the tree today and over time.</summary>
public sealed record BusinessOrganizationDetailsDto
{
    /// <summary>The organization's id.</summary>
    [Required]
    public required Guid Id { get; init; }

    /// <summary>Its number, used in its URL.</summary>
    [Required]
    public required int Key { get; init; }

    /// <summary>Its short code.</summary>
    [Required]
    public required string Code { get; init; }

    /// <summary>What it is called.</summary>
    [Required]
    public required string Name { get; init; }

    /// <summary>What it is for.</summary>
    public string? Description { get; init; }

    /// <summary>Its level label's id; null when it has none.</summary>
    public Guid? LevelLabelId { get; init; }

    /// <summary>The name of its level label, such as Division; null when it has none.</summary>
    public string? LevelLabel { get; init; }

    /// <summary>Whether it is the top of the tree, which has no parent and cannot be ended or deleted.</summary>
    [Required]
    public required bool IsRoot { get; init; }

    /// <summary>Whether it is planned, active or ended today.</summary>
    [Required]
    public required BusinessOrganizationState State { get; init; }

    /// <summary>How deep it sits today, the root being 1; null when it is not in the tree today.</summary>
    public int? Level { get; init; }

    /// <summary>The first day it is in the tree; null for the root, which always is.</summary>
    public LocalDate? StartsOn { get; init; }

    /// <summary>The last day it is in the tree; null when it has no end.</summary>
    public LocalDate? EndsOn { get; init; }

    /// <summary>The organizations above it today, root first; the last is its parent.</summary>
    [Required]
    public required IReadOnlyList<BusinessOrganizationReferenceDto> Ancestors { get; init; }

    /// <summary>The organizations directly beneath it today, by name.</summary>
    [Required]
    public required IReadOnlyList<BusinessOrganizationReferenceDto> Children { get; init; }

    /// <summary>Every parent it has had, has and will have, in date order. Empty for the root.</summary>
    [Required]
    public required IReadOnlyList<BusinessOrganizationParentPeriodDto> ParentPeriods { get; init; }

    /// <summary>
    /// Whether it can be deleted: nothing has ever been, or is planned to be, beneath it, and it has never owned a record that still exists.
    /// Any other is ended instead.
    /// </summary>
    [Required]
    public required bool CanBeDeleted { get; init; }
}
