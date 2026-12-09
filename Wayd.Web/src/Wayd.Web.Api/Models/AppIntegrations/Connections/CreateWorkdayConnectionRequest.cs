using Wayd.AppIntegration.Application.Connections.Commands.Workday;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Creates a Workday connection that syncs employees; send it with the type discriminator <c>workday</c>.</summary>
public sealed record CreateWorkdayConnectionRequest : CreateConnectionRequest
{
    /// <summary>The WSDL URL from Workday's "View API Clients" screen (with or without <c>?wsdl</c>).</summary>
    public required string WsdlUrl { get; set; }

    /// <summary>The Integration System User username.</summary>
    public required string IsuUsername { get; set; }

    /// <summary>The Integration System User password.</summary>
    public required string IsuPassword { get; set; }

    /// <summary>Which Workday worker identifier maps onto <c>Employee.EmployeeNumber</c>.</summary>
    public WorkdayWorkerKey WorkerKey { get; set; } = WorkdayWorkerKey.EmployeeId;

    /// <summary>When true, terminated/inactive workers are also returned by the sync.</summary>
    public bool IncludeInactive { get; set; }

    /// <summary>Which uniquely-indexed Employee field the sync upsert matches on.</summary>
    public EmployeeMatchProperty MatchBy { get; set; } = EmployeeMatchProperty.Email;

    /// <summary>
    /// When true, use Workday's <c>User_ID</c> as the email source when <c>Contact_Data</c> is
    /// missing — provided the User_ID parses as a valid email. For tenants whose ISU security group is not
    /// granted Worker Data: Personal Contact Information.
    /// </summary>
    public bool UseUserIdAsEmailFallback { get; set; }

    /// <summary>
    /// When true, sync reads each worker's <c>Preferred_Name_Data</c> in preference to
    /// <c>Legal_Name_Data</c>, falling back to legal per-component when a preferred component is
    /// missing. Default off.
    /// </summary>
    public bool UsePreferredName { get; set; }

    /// <summary>
    /// When true, names that come back from Workday in all-caps are title-cased before storage.
    /// Mixed-case input is preserved. Default true.
    /// </summary>
    public bool NormalizeNameCasing { get; set; } = true;

    /// <summary>
    /// Workday <c>Organization_Type_ID</c> that drives <c>Employee.Department</c>. Defaults to
    /// <c>SUPERVISORY</c> (Workday's universal reporting-hierarchy type). After the first init
    /// probe, admins can pick from the discovered catalog (e.g. <c>COST_CENTER</c>,
    /// <c>BUSINESS_UNIT</c>, tenant-custom types). Set to null to skip Department sync.
    /// </summary>
    public string? DepartmentOrganizationTypeId { get; set; } = "SUPERVISORY";

    /// <summary>
    /// Optional admin-configured rules that filter workers out of the sync. Each rule names an
    /// Organization_Type_ID plus the WID of an org of that type; workers in that org are dropped
    /// before upsert. Empty by default.
    /// </summary>
    public List<WorkdayOrgExclusionRequest>? OrgExclusions { get; set; }

    public CreateWorkdayConnectionCommand ToCommand()
        => new(
            Name, Description, WsdlUrl, IsuUsername, IsuPassword, WorkerKey, IncludeInactive, MatchBy,
            UseUserIdAsEmailFallback, UsePreferredName, NormalizeNameCasing, DepartmentOrganizationTypeId,
            OrgExclusions?.Select(e => new WorkdayOrgExclusionInput(e.OrganizationTypeId, e.OrganizationReference, e.DisplayName)).ToList());
}

/// <summary>
/// A rule that drops the workers of one Workday organization from the sync: its <c>Organization_Type_ID</c>,
/// the organization's WID, and an optional name to show for it.
/// </summary>
public sealed record WorkdayOrgExclusionRequest(
    string OrganizationTypeId,
    string OrganizationReference,
    string? DisplayName);

public sealed class CreateWorkdayConnectionRequestValidator : CustomValidator<CreateWorkdayConnectionRequest>
{
    public CreateWorkdayConnectionRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        Include(new CreateConnectionRequestValidator());

        RuleFor(x => x.WsdlUrl).NotEmpty().MaximumLength(1024);
        RuleFor(x => x.IsuUsername).NotEmpty().MaximumLength(256);
        RuleFor(x => x.IsuPassword).NotEmpty().MaximumLength(512);
    }
}
