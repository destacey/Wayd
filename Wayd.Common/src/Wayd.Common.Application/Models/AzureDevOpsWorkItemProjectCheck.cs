namespace Wayd.Common.Application.Models;

/// <summary>
/// Where a set of work items stands in Azure DevOps against the projects Wayd syncs, from looking
/// each one up across the organization.
/// </summary>
/// <param name="OutsideProjects">The ids of the items now in a project outside the synced set, in ascending order.</param>
/// <param name="NotReturned">
/// The ids Azure DevOps returned nothing for, in ascending order. Such an item was destroyed, is in a
/// recycle bin, or is somewhere the connection's token cannot read: Azure DevOps answers the same way
/// for all three.
/// </param>
public sealed record AzureDevOpsWorkItemProjectCheck(int[] OutsideProjects, int[] NotReturned);
