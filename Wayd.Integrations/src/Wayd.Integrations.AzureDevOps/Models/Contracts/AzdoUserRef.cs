using Wayd.Common.Application.Interfaces.ExternalWork;

namespace Wayd.Integrations.AzureDevOps.Models.Contracts;

/// <summary>
/// An Azure DevOps identity as referenced on a work item. <see cref="ExternalId"/> carries the
/// AzDO identity GUID, which, unlike the email, survives address changes.
/// </summary>
public sealed record AzdoUserRef : IExternalUserRef
{
    public required string ExternalId { get; init; }
    public string? Email { get; init; }
    public string? DisplayName { get; init; }
    public string? Handle { get; init; }
}
