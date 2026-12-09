using Wayd.AppIntegration.Application.Connections.Commands.Workday;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Updates a Workday connection; send it with the type discriminator <c>workday</c>.</summary>
public sealed record UpdateWorkdayConnectionRequest : UpdateConnectionRequest
{
    /// <summary>The WSDL URL from Workday's "View API Clients" screen.</summary>
    public required string WsdlUrl { get; set; }

    /// <summary>The Integration System User username.</summary>
    public required string IsuUsername { get; set; }

    /// <summary>
    /// The Integration System User password. Leave blank to keep the stored value, unless the update changes
    /// the WSDL URL's host or tenant, or the ISU username, which needs it entered again.
    /// </summary>
    /// <remarks>
    /// A stored credential is only sent where it was entered for. There is no way to clear it: the connection
    /// cannot function without a credential, so removal means deleting the connection.
    /// </remarks>
    public string? IsuPassword { get; set; }

    /// <summary>Which Workday worker identifier maps onto <c>Employee.EmployeeNumber</c>.</summary>
    public WorkdayWorkerKey WorkerKey { get; set; } = WorkdayWorkerKey.EmployeeId;

    /// <summary>When true, terminated/inactive workers are also returned by the sync.</summary>
    public bool IncludeInactive { get; set; }

    /// <summary>Which uniquely-indexed Employee field the sync upsert matches on.</summary>
    public EmployeeMatchProperty MatchBy { get; set; } = EmployeeMatchProperty.Email;

    /// <summary>
    /// When true, use Workday's <c>User_ID</c> as the email source when <c>Contact_Data</c> is
    /// missing — provided the User_ID parses as a valid email.
    /// </summary>
    public bool UseUserIdAsEmailFallback { get; set; }

    /// <summary>
    /// When true, sync reads each worker's <c>Preferred_Name_Data</c> in preference to
    /// <c>Legal_Name_Data</c>, falling back to legal per-component when missing. Default off.
    /// </summary>
    public bool UsePreferredName { get; set; }

    /// <summary>
    /// When true, names that come back from Workday in all-caps are title-cased before storage.
    /// Mixed-case input is preserved. Default true.
    /// </summary>
    public bool NormalizeNameCasing { get; set; } = true;

    /// <summary>
    /// Workday <c>Organization_Type_ID</c> that drives <c>Employee.Department</c>. Pick from the
    /// discovered catalog on the connection (populated by the init probe), or null to skip.
    /// </summary>
    public string? DepartmentOrganizationTypeId { get; set; }

    /// <summary>
    /// Admin-configured rules that filter workers out of the sync. Replace-the-list semantics: the
    /// supplied collection becomes the new full set (omitted or empty means no exclusions).
    /// </summary>
    public List<WorkdayOrgExclusionRequest>? OrgExclusions { get; set; }

    public UpdateWorkdayConnectionCommand ToCommand()
        => new(
            Id, Name, Description, WsdlUrl, IsuUsername, IsuPassword, WorkerKey, IncludeInactive, MatchBy,
            UseUserIdAsEmailFallback, UsePreferredName, NormalizeNameCasing, DepartmentOrganizationTypeId,
            OrgExclusions?.Select(e => new WorkdayOrgExclusionInput(e.OrganizationTypeId, e.OrganizationReference, e.DisplayName)).ToList());
}

public sealed class UpdateWorkdayConnectionRequestValidator : CustomValidator<UpdateWorkdayConnectionRequest>
{
    public UpdateWorkdayConnectionRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        Include(new UpdateConnectionRequestValidator());

        RuleFor(x => x.WsdlUrl).NotEmpty().MaximumLength(1024);
        RuleFor(x => x.IsuUsername).NotEmpty().MaximumLength(256);
        RuleFor(x => x.IsuPassword).MaximumLength(512);
    }
}
