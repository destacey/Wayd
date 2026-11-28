import { ExportOutlined } from '@ant-design/icons'
import Link from 'next/link'
import type { ReactNode } from 'react'

import { teamUrl, type TeamUrlTarget } from '@/src/utils'
import { safeLinkHref } from '@/src/components/common/markdown/wysiwyg/safe-urls'
import DependencyHealthTag from '@/src/components/common/work/dependency-health-tag'
import WorkStatusTag from '@/src/components/common/work/work-status-tag'
import type { SourceLinkDto } from '@/src/services/api/wayd.schemas'
import type { DependencyHealth, StatusCategoryId } from '@/src/components/types'

/**
 * Cell renderers for WaydGrid columns — plain functions of the domain object,
 * called inline: `cell: ({ row }) => renderTeamLink(row.original.team)`. Each
 * returns `null` for a missing value so an empty cell renders nothing.
 */

/** A team/team-of-teams reference that can be rendered as a link. */
export interface TeamLinkTarget extends TeamUrlTarget {
  name: string
}

/**
 * Renders a team (or team-of-teams) as a link to its page, routing via the
 * shared {@link teamUrl} helper. Returns `null` when there's no team.
 */
export const renderTeamLink = (
  team: TeamLinkTarget | null | undefined,
): ReactNode => {
  if (!team) return null
  return <Link href={teamUrl(team)}>{team.name}</Link>
}

/**
 * A `NavigationDto`-shaped reference — a keyed entity with a display name.
 * Covers planning intervals, projects, portfolios, programs, etc.
 */
export interface NavLinkTarget {
  key: number | string
  name: string
}

/**
 * Renders a keyed entity as a `<Link>` to `hrefBase/{key}` with its name, or
 * `null` when absent. The base building block for the simple `NavigationDto`
 * link renderers below (whose routes are plain, non-branching templates, so —
 * unlike teams — they don't warrant a separate `*Url` helper).
 */
const renderNavLink = (
  entity: NavLinkTarget | null | undefined,
  hrefBase: string,
): ReactNode => {
  if (!entity) return null
  return <Link href={`${hrefBase}/${entity.key}`}>{entity.name}</Link>
}

/** Renders a planning interval as a link to its page. */
export const renderPlanningIntervalLink = (
  planningInterval: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(planningInterval, '/planning/planning-intervals')

/** Renders a project as a link to its page. */
export const renderProjectLink = (
  project: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(project, '/ppm/projects')

/** Renders a portfolio as a link to its page. */
export const renderPortfolioLink = (
  portfolio: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(portfolio, '/ppm/portfolios')

/** Renders a program as a link to its page. */
export const renderProgramLink = (
  program: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(program, '/ppm/programs')

/** Renders a workspace as a link to its page. */
export const renderWorkspaceLink = (
  workspace: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(workspace, '/work/workspaces')

/** Renders a product as a link to its page. */
export const renderProductLink = (
  product: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(product, '/product-management/products')

/**
 * Renders a version as a link to its page.
 *
 * The label is whatever the reference carries in `name`, which for a version is its number — the
 * DTO puts the number there because that is what identifies a version to a reader.
 */
export const renderVersionLink = (
  version: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(version, '/product-management/versions')

/**
 * Renders a release as a link to its page.
 *
 * The label is whatever the reference carries in `name`, which for a release is its own version
 * label — distinct from the version numbers of the artifacts it announced.
 */
export const renderReleaseLink = (
  release: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(release, '/product-management/releases')

/**
 * Renders a release package as a link to its page.
 *
 * Labeled by whatever the reference carries in `name`, which for a package is its own version —
 * distinct from any component version inside it.
 */
export const renderPackageLink = (
  releasePackage: NavLinkTarget | null | undefined,
): ReactNode =>
  renderNavLink(releasePackage, '/product-management/release-packages')

/** Renders a deployment as a link to its page. */
export const renderDeploymentLink = (
  deployment: NavLinkTarget | null | undefined,
): ReactNode => renderNavLink(deployment, '/product-management/deployments')

/** A sprint reference, optionally carrying its team's code for the label. */
export interface SprintLinkTarget extends NavLinkTarget {
  team?: { code?: string | null } | null
}

/**
 * Renders a sprint as a link to its page. By default the team code is appended
 * as `Name (CODE)` when present (matching the ag-grid renderer); pass
 * `showTeamCode: false` to show just the name. Returns `null` when absent.
 */
export const renderSprintLink = (
  sprint: SprintLinkTarget | null | undefined,
  { showTeamCode = true }: { showTeamCode?: boolean } = {},
): ReactNode => {
  if (!sprint) return null
  const code = sprint.team?.code
  const label = showTeamCode && code ? `${sprint.name} (${code})` : sprint.name
  return <Link href={`/work/sprints/${sprint.key}`}>{label}</Link>
}

/** A user reference: identified by `id`, labeled by `userName`. */
export interface UserLinkTarget {
  id: string
  userName?: string | null
}

/**
 * Renders a user as a link to their management page. Returns `null` when
 * absent. Users route by `id` (not `key`) and are labeled by `userName`.
 */
export const renderUserLink = (
  user: UserLinkTarget | null | undefined,
): ReactNode => {
  if (!user) return null
  return (
    <Link href={`/settings/user-management/users/${user.id}`}>
      {/* Fall back to the id so the link always has accessible text. */}
      {user.userName || user.id}
    </Link>
  )
}

/**
 * A work item reference: keyed within its workspace, optionally carrying a
 * link to the outside system it came from. Both the primary and parent work-item renderers share
 * this shape (the parent nav DTO uses `workspaceKey` directly rather than a
 * nested `workspace`).
 */
export interface WorkItemLinkTarget {
  key: string
  workspaceKey: string
  sourceLink?: SourceLinkDto | null
  /** Optional label; defaults to the key. */
  label?: string | null
}

/**
 * Renders a work item as a link to its detail page, with an optional
 * link icon to the outside system when `sourceLink` is set. Returns
 * `null` when absent. The label defaults to the work item's key.
 */
export const renderWorkItemLink = (
  workItem: WorkItemLinkTarget | null | undefined,
): ReactNode => {
  if (!workItem) return null
  const externalHref = safeLinkHref(workItem.sourceLink?.url)
  return (
    <>
      <Link
        href={`/work/workspaces/${workItem.workspaceKey}/work-items/${workItem.key}`}
        prefetch={false}
      >
        {workItem.label ?? workItem.key}
      </Link>
      {externalHref && (
        <Link
          href={externalHref}
          target="_blank"
          rel="noopener noreferrer"
          title={`Open in ${workItem.sourceLink?.systemName}`}
          style={{ marginLeft: '5px' }}
        >
          <ExportOutlined style={{ width: '10px' }} />
        </Link>
      )}
    </>
  )
}

/** An assignable employee reference: keyed, labeled by name. */
export interface AssignedToLinkTarget {
  key: number | string
  name?: string | null
}

/** An employee reference: keyed, labeled by name. */
export type EmployeeLinkTarget = AssignedToLinkTarget

/**
 * Renders an employee as a link to their organization page, labeled by name.
 * Returns `null` when there is none, such as an unassigned commander.
 */
export const renderEmployeeLink = (
  employee: EmployeeLinkTarget | null | undefined,
): ReactNode => renderAssignedToLink(employee)

/**
 * Renders an assigned employee as a link to their organization page. Returns
 * `null` when unassigned. (Employees route by `key` here, unlike the user-
 * management {@link renderUserLink}, which routes by `id`.)
 */
export const renderAssignedToLink = (
  assignedTo: AssignedToLinkTarget | null | undefined,
): ReactNode => {
  if (!assignedTo) return null
  return (
    <Link href={`/organizations/employees/${assignedTo.key}`} prefetch={false}>
      {assignedTo.name}
    </Link>
  )
}

/** A work status paired with its category (drives the tag color). */
export interface WorkStatusTagTarget {
  status: string
  statusCategory: { id: StatusCategoryId }
}

/**
 * Renders a work item's status as a colored {@link WorkStatusTag}, keyed off the
 * status category. Returns `null` when there's no status.
 */
export const renderWorkStatusTag = (
  item: WorkStatusTagTarget | null | undefined,
): ReactNode => {
  if (!item?.status) return null
  return (
    <WorkStatusTag status={item.status} category={item.statusCategory.id} />
  )
}

/** A dependency health reference (the id drives the tag color + tooltip). */
export interface DependencyHealthTarget {
  id: DependencyHealth
  name: string
}

/**
 * Renders a dependency's health as a colored {@link DependencyHealthTag} with
 * its explanatory tooltip. Returns `null` when there's no health.
 */
export const renderDependencyHealthTag = (
  health: DependencyHealthTarget | null | undefined,
): ReactNode => {
  if (!health) return null
  return <DependencyHealthTag name={health.name} health={health.id} />
}
