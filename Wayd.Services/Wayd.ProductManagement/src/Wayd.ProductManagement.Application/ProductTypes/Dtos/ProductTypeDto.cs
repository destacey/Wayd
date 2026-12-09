using Wayd.ProductManagement.Domain.Models;

namespace Wayd.ProductManagement.Application.ProductTypes.Dtos;

/// <summary>
/// A product type as a catalog row.
/// </summary>
public sealed record ProductTypeDto
{
    /// <summary>The product type's id.</summary>
    public Guid Id { get; init; }

    /// <summary>The type's auto-generated numeric key, an alternate to <c>id</c>.</summary>
    public int Key { get; init; }

    /// <summary>What the organization calls this type, such as "Service" or "Product Line".</summary>
    public string Name { get; init; } = default!;

    /// <summary>Optional explanation shown to administrators choosing a type. Null when none is recorded.</summary>
    public string? Description { get; init; }

    /// <summary>Whether versions can be cut against nodes of this type.</summary>
    public bool IsReleasable { get; init; }

    /// <summary>Display position when presenting the catalog. Presentation only.</summary>
    public int Order { get; init; }

    /// <summary>Whether new products can still be created with this type.</summary>
    public bool IsActive { get; init; }

    /// <summary>Platform-seeded types are read-only: deactivate rather than delete or edit.</summary>
    public bool IsSystem { get; init; }

    /// <summary>
    /// How many products currently carry this type. Lets a caller see what deactivating would affect.
    /// </summary>
    public int ProductCount { get; init; }

    /// <summary>
    /// Maps the type, for <c>ProjectToType</c>. Everything but the count is same-named.
    /// </summary>
    /// <remarks>
    /// Built per call rather than registered globally, because the count reads a second set and the
    /// global config has no request-scoped DbContext to close over.
    /// </remarks>
    public static TypeAdapterConfig CreateTypeAdapterConfig(IProductManagementDbContext dbContext)
    {
        var config = new TypeAdapterConfig();

        config.NewConfig<ProductType, ProductTypeDto>()
            .Map(dto => dto.ProductCount, t => dbContext.Products.Count(p => p.ProductTypeId == t.Id));

        return config;
    }
}
