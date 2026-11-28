using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Models;

namespace Wayd.Common.Domain.Interfaces.AppIntegrations;

/// <summary>
/// What other modules know of an outside system: which one it is and where it shows its records. Their copies of
/// it are kept from AppIntegration's <c>ExternalSystem</c>, and a record names its system by
/// <see cref="Connector"/> and <see cref="SystemId"/>, never by <see cref="Id"/>.
/// </summary>
public interface ISimpleExternalSystem
{
    /// <summary>The system row's id, shared by every copy of it.</summary>
    Guid Id { get; }

    /// <summary>The kind of system.</summary>
    Connector Connector { get; }

    /// <summary>The system's own identifier for itself, such as the Azure DevOps organization id.</summary>
    string SystemId { get; }

    /// <summary>The name the system is shown by, which labels links to it.</summary>
    string Name { get; }

    /// <summary>Where the system shows each kind of record.</summary>
    ExternalLinkTemplates LinkTemplates { get; }
}
