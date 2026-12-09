using Wayd.Common.Domain.Enums.ProductManagement;

namespace Wayd.ProductManagement.Application.DeploymentEnvironments.Dtos;

/// <summary>
/// A deployment target.
/// </summary>
public sealed record DeploymentEnvironmentDto
{
    /// <summary>The environment's id.</summary>
    public Guid Id { get; init; }

    /// <summary>The environment's auto-generated numeric key, an alternate to <c>id</c>.</summary>
    public int Key { get; init; }

    /// <summary>What the organization calls the environment, such as "Production", "prod-eu" or "QA2".</summary>
    public string Name { get; init; } = default!;

    /// <summary>
    /// What kind of target this is. Every delivery measure scoped to production counts on this rather
    /// than on the name, which is free text and endlessly varied.
    /// </summary>
    public EnvironmentCategory Category { get; init; }

    /// <summary>
    /// Position in a progressive rollout, lowest first. Environments sharing a ring are deployed to
    /// together; the value carries no meaning beyond ordering.
    /// </summary>
    public int RingOrder { get; init; }

    /// <summary>Whether this environment can still be deployed into.</summary>
    public bool IsActive { get; init; }

    /// <summary>
    /// How many deployments have targeted it, so a caller can see what deactivating would affect.
    /// </summary>
    public int DeploymentCount { get; init; }
}
