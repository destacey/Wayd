using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.StatusWorkflows.Dtos;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.ProductManagement.Domain.Models;
using Wayd.ProductManagement.Domain;

// The delivery artifact record, not System.Version.
using Version = Wayd.ProductManagement.Domain.Models.Version;

namespace Wayd.ProductManagement.Application.Versions.Dtos;

/// <summary>
/// A version of one product.
/// </summary>
/// <remarks>
/// <see cref="Number"/> is free text and is never parsed. Callers presenting a list order by
/// <see cref="ReleasedAt"/> then <see cref="Sequence"/>, never by the version string.
/// </remarks>
public sealed record VersionDto : IMapFrom<Version>
{
    /// <summary>The version's id.</summary>
    public Guid Id { get; init; }

    /// <summary>The version's auto-generated numeric key, an alternate to <c>id</c>.</summary>
    public int Key { get; init; }

    /// <summary>The product this version is for.</summary>
    public NavigationDto Product { get; init; } = default!;

    /// <summary>The version as the organization writes it. Free text, never parsed.</summary>
    public string Number { get; init; } = default!;

    /// <summary>An optional human name for the version, where a team gives one.</summary>
    public string? Name { get; init; }

    /// <summary>Engineering notes on what changed in this version, written for an engineering reader rather than customers. Null when none.</summary>
    public string? Notes { get; init; }

    /// <summary>A manual ordering override, used only where chronology misleads.</summary>
    public long? Sequence { get; init; }

    /// <summary>The calendar date (YYYY-MM-DD) the version is expected to ship. Null when not planned.</summary>
    public LocalDate? TargetDate { get; init; }

    /// <summary>When scope was frozen: the build or tag that cut the version. Null until cut; a version can be released without being cut.</summary>
    public Instant? CutAt { get; init; }

    /// <summary>When the version actually shipped. Null until released.</summary>
    public Instant? ReleasedAt { get; init; }

    /// <summary>The version's current status: the organization's name for it, its category and its well-known alias.</summary>
    public StatusNavigationDto Status { get; init; } = default!;

    /// <remarks>
    /// <see cref="Product"/> needs no entry: its members are same-named, so convention flattens the
    /// navigation onto the nav DTO. The status cannot be inferred — it is flattened across four columns.
    /// <para>
    /// There is deliberately no package here. A version carries no foreign key to the package it
    /// shipped in; membership is recorded by the package's manifest, and the packages query resolves it
    /// the other way with <c>containingProductId</c>.
    /// </para>
    /// </remarks>
    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Version, VersionDto>()
            .Map(dest => dest.Status, src => new StatusNavigationDto
            {
                Id = src.StatusId,
                Name = src.StatusName,
                Category = src.StatusCategory,
                CategoryLabel = WorkflowOwners.CategoryLabel(ProductWorkflowOwners.Version.Key, src.StatusCategory),
                Alias = src.StatusAliasValue,
            });
    }
}
