using Wayd.ProductManagement.Domain.Models;

namespace Wayd.ProductManagement.Application.ProductTagCategories.Dtos;

/// <summary>
/// A tag category and the tags on it.
/// </summary>
public sealed record ProductTagCategoryDto
{
    /// <summary>The tag category's id.</summary>
    public Guid Id { get; init; }

    /// <summary>The category's auto-generated numeric key, an alternate to <c>id</c>.</summary>
    public int Key { get; init; }

    /// <summary>What the organization calls this category.</summary>
    public string Name { get; init; } = default!;

    /// <summary>What the category is for, shown when choosing tags. Null when none is recorded.</summary>
    public string? Description { get; init; }

    /// <summary>Whether a product can carry several tags from this category.</summary>
    public bool AllowsMany { get; init; }

    /// <summary>Display position when presenting the categories. Presentation only.</summary>
    public int Order { get; init; }

    /// <summary>Whether products can still be tagged in this category.</summary>
    public bool IsActive { get; init; }

    /// <summary>Platform-seeded categories are read-only: they cannot be edited or deleted.</summary>
    public bool IsSystem { get; init; }

    /// <summary>Every tag in the category, active or not, in no particular order.</summary>
    public IReadOnlyCollection<ProductTagOptionDto> Tags { get; init; } = [];

    /// <summary>
    /// Maps a category and its tags, for <c>ProjectToType</c>.
    /// </summary>
    /// <remarks>
    /// Built per call rather than registered globally, because both members below read a second set
    /// and the global config has no request-scoped DbContext to close over.
    /// <para>
    /// The tags arrive in no particular order, which is deliberate — a tag holds no position on its
    /// category, so whoever presents them sorts them.
    /// </para>
    /// </remarks>
    public static TypeAdapterConfig CreateTypeAdapterConfig(IProductManagementDbContext dbContext)
    {
        var config = new TypeAdapterConfig();

        config.NewConfig<ProductTag, ProductTagOptionDto>()
            .Map(dto => dto.ProductCount, t => dbContext.ProductTagAssignments.Count(a => a.TagId == t.Id));

        config.NewConfig<ProductTagCategory, ProductTagCategoryDto>()
            .Map(dto => dto.Tags, c => dbContext.ProductTags.Where(t => t.CategoryId == c.Id));

        return config;
    }
}

/// <summary>One tag within a tag category, as listed under its category.</summary>
public sealed record ProductTagOptionDto
{
    /// <summary>The tag's id.</summary>
    public Guid Id { get; init; }

    /// <summary>The tag's label, unique within its category ignoring case.</summary>
    public string Name { get; init; } = default!;

    /// <summary>What the label means, where it is not obvious. Null when none is recorded.</summary>
    public string? Description { get; init; }

    /// <summary>Whether products can still be given this tag. A deactivated tag stays on products that already carry it.</summary>
    public bool IsActive { get; init; }

    /// <summary>
    /// How many products currently carry this tag, so a caller can see what deactivating would affect.
    /// </summary>
    public int ProductCount { get; init; }
}
