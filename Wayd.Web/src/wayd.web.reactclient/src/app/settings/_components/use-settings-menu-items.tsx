'use client'

import type { ItemType, MenuItemType } from 'antd/es/menu/interface'
import useAuth from '@/src/components/contexts/auth'
import { useFeatureFlag } from '@/src/hooks'
import { useGetImportDefinitionsQuery } from '@/src/store/features/admin/imports-api'
import { useGetWorkflowOwnerTypesQuery } from '@/src/store/features/common/status-workflows-api'
import {
  buildRouteKeyMap,
  filterAndTransformMenuItem,
  Item,
  menuItem,
  MenuItem,
  restrictedMenuSection,
  restrictedPermissionMenuItem,
} from '@/src/app/_components/menu/menu-helper'

interface SettingsMenuOptions {
  businessOrganizationTypes: boolean
  planningPoker: boolean
  productManagement: boolean
  incidentManagement: boolean
  demandManagement: boolean
  kpis: boolean
  imports: boolean
  workflowSchemes: boolean
}

/**
 * Groups ordered most- to least-visited. Do not give a single link its own
 * group: headings would then take more of the rail than destinations. A page
 * goes in the group of the area it is about; System holds only what is global
 * to the platform, so a system settings section about one area, such as Sprint
 * Metrics or Team Metrics, goes under that area. Scoring Models sits in PPM (a
 * scoring model ranks projects and is set per portfolio), and Connections and
 * KPI Categories in System (platform infrastructure, and categories every
 * area's scorecards share).
 *
 * A group is a `restrictedMenuSection`, so it disappears entirely when the
 * viewer can see none of its children — a heading over nothing is worse than
 * no heading.
 */
const buildSettingsMenuItems = (
  options: SettingsMenuOptions,
): (Item | MenuItem)[] => [
  restrictedMenuSection('Access', 'access', undefined, undefined, [
    restrictedPermissionMenuItem(
      'Permissions.Users.View',
      'Users',
      'access.users',
      '/settings/user-management/users',
    ),
    restrictedPermissionMenuItem(
      'Permissions.Roles.View',
      'Roles',
      'access.roles',
      '/settings/user-management/roles',
    ),
    restrictedPermissionMenuItem(
      'Permissions.AccessElevations.View',
      'Admin Access',
      'access.admin-access',
      '/settings/user-management/admin-access',
    ),
    restrictedPermissionMenuItem(
      'Permissions.OidcProviders.View',
      'Identity Providers',
      'access.identity-providers',
      '/settings/auth/providers',
    ),
  ]),

  restrictedMenuSection('Organization', 'organization', undefined, undefined, [
    ...(options.businessOrganizationTypes
      ? [
          restrictedPermissionMenuItem(
            'Permissions.BusinessOrganizations.Manage',
            'Business Organization Types',
            'organization.business-organization-types',
            '/settings/organization/business-organization-types',
          ),
        ]
      : []),
    restrictedPermissionMenuItem(
      'Permissions.HolidayCalendars.View',
      'Holiday Calendars',
      'organization.holiday-calendars',
      '/settings/organization/holiday-calendars',
    ),
    restrictedPermissionMenuItem(
      'Permissions.TeamMemberRoles.View',
      'Team Member Roles',
      'organization.team-member-roles',
      '/settings/organization/team-member-roles',
    ),
    restrictedPermissionMenuItem(
      'Permissions.SystemSettings.View',
      'Team Metrics',
      'organization.team-metrics',
      '/settings/organization/team-metrics',
    ),
  ]),

  ...(options.planningPoker
    ? [
        restrictedMenuSection('Planning', 'planning', undefined, undefined, [
          restrictedPermissionMenuItem(
            'Permissions.EstimationScales.View',
            'Estimation Scales',
            'planning.estimation-scales',
            '/settings/planning/estimation-scales',
          ),
        ]),
      ]
    : []),

  ...(options.productManagement
    ? [
        restrictedMenuSection(
          'Product Management',
          'product-management',
          undefined,
          undefined,
          [
            restrictedPermissionMenuItem(
              'Permissions.ProductTagCategories.View',
              'Product Tags',
              'product-management.product-tags',
              '/settings/product-management/product-tags',
            ),
            ...(options.incidentManagement
              ? [
                  restrictedPermissionMenuItem(
                    'Permissions.IncidentSeveritySets.View',
                    'Incident Severity Sets',
                    'product-management.incident-severity-sets',
                    '/settings/product-management/incident-severity-sets',
                  ),
                ]
              : []),
          ],
        ),
      ]
    : []),

  ...(options.demandManagement
    ? [
        restrictedMenuSection(
          'Demand Management',
          'demand-management',
          undefined,
          undefined,
          [
            restrictedPermissionMenuItem(
              'Permissions.DemandManagement.Manage',
              'Channels',
              'demand-management.channels',
              '/settings/demand-management/channels',
            ),
            restrictedPermissionMenuItem(
              'Permissions.DemandManagement.Manage',
              'Request Tags',
              'demand-management.request-tags',
              '/settings/demand-management/request-tags',
            ),
          ],
        ),
      ]
    : []),

  restrictedMenuSection('PPM', 'ppm', undefined, undefined, [
    restrictedPermissionMenuItem(
      'Permissions.ExpenditureCategories.View',
      'Expenditure Categories',
      'ppm.expenditure-categories',
      '/settings/ppm/expenditure-categories',
    ),
    restrictedPermissionMenuItem(
      'Permissions.ProjectLifecycles.View',
      'Project Lifecycles',
      'ppm.project-lifecycles',
      '/settings/ppm/project-lifecycles',
    ),
    restrictedPermissionMenuItem(
      'Permissions.ScoringModels.View',
      'Scoring Models',
      'ppm.scoring-models',
      '/settings/scoring/scoring-models',
    ),
  ]),

  // Work types and processes carry no View permission of their own,
  // so they are plain items — the group is reachable by anyone who can open
  // settings at all.
  menuItem('Work Management', 'work-management', undefined, undefined, [
    menuItem(
      'Work Types',
      'work-management.work-types',
      '/settings/work-management/work-types',
    ),
    menuItem(
      'Work Processes',
      'work-management.work-processes',
      '/settings/work-management/work-processes',
    ),
    restrictedPermissionMenuItem(
      'Permissions.SystemSettings.View',
      'Sprint Metrics',
      'work-management.sprint-metrics',
      '/settings/work-management/sprint-metrics',
    ),
  ]),

  restrictedMenuSection('System', 'system', undefined, undefined, [
    restrictedPermissionMenuItem(
      'Permissions.SystemSettings.View',
      'General',
      'system.general',
      '/settings/system/general',
    ),
    restrictedPermissionMenuItem(
      'Permissions.SystemSettings.View',
      'Scheduling',
      'system.scheduling',
      '/settings/system/scheduling',
    ),
    ...(options.kpis
      ? [
          restrictedPermissionMenuItem(
            'Permissions.Kpis.Administer',
            'KPI Categories',
            'system.kpi-categories',
            '/settings/system/kpi-categories',
          ),
          restrictedPermissionMenuItem(
            'Permissions.SystemSettings.View',
            'KPI Metrics',
            'system.kpi-metrics',
            '/settings/system/kpi-metrics',
          ),
        ]
      : []),
    restrictedPermissionMenuItem(
      'Permissions.FeatureFlags.View',
      'Modules',
      'system.modules',
      '/settings/system/modules',
    ),
    restrictedPermissionMenuItem(
      'Permissions.FeatureFlags.View',
      'Feature Flags',
      'system.feature-flags',
      '/settings/feature-management/feature-flags',
    ),
    restrictedPermissionMenuItem(
      'Permissions.StatusWorkflows.View',
      'Status Workflows',
      'system.status-workflows',
      '/settings/status-workflows',
    ),
    // Only owner types with record types have schemes; until one does, the page would be empty.
    ...(options.workflowSchemes
      ? [
          restrictedPermissionMenuItem(
            'Permissions.StatusWorkflows.View',
            'Workflow Schemes',
            'system.workflow-schemes',
            '/settings/workflow-schemes',
          ),
        ]
      : []),
    restrictedPermissionMenuItem(
      'Permissions.Connections.View',
      'Connections',
      'system.connections',
      '/settings/connections',
    ),
    // Not a permission entry: what gates an import is whatever gates submitting that kind of file, and
    // there are many of those. The viewer sees this when at least one is theirs to submit, which is the
    // same condition under which the page has anything on it.
    ...(options.imports
      ? [menuItem('Imports', 'system.imports', '/settings/imports')]
      : []),
    restrictedPermissionMenuItem(
      'Permissions.BackgroundJobs.View',
      'Background Jobs',
      'system.background-jobs',
      '/settings/background-jobs',
    ),
    restrictedPermissionMenuItem(
      'Permissions.Messaging.View',
      'Messaging',
      'system.messaging',
      '/settings/messaging',
    ),
  ]),
]

/**
 * Turns each top-level entry into a non-collapsible group heading.
 *
 * The shared transform builds submenus, which suit the deep app sider. Settings
 * is shallow enough that always-open saves a click on every move between
 * groups, the common case here; the filter box covers a long list.
 */
const asGroups = (items: ItemType<MenuItemType>[]): ItemType<MenuItemType>[] =>
  items.map((item) =>
    item != null && 'children' in item
      ? ({ ...item, type: 'group' } as ItemType<MenuItemType>)
      : item,
  )

/**
 * The first page the viewer can actually open, for `/settings` to land on.
 *
 * Read off the filtered menu rather than hardcoded, so it follows the same
 * permission and feature-flag rules the rail does — a viewer who cannot see
 * Users is sent to whatever their first group holds instead of bounced.
 *
 * Undefined when the whole rail is empty.
 */
export const firstSettingsRoute = (
  items: ItemType<MenuItemType>[],
): string | undefined => {
  for (const item of items) {
    if (item == null) continue
    const children = (item as { children?: ItemType<MenuItemType>[] }).children
    if (children) {
      const nested = firstSettingsRoute(children)
      if (nested) return nested
      continue
    }
    const route = (item as { route?: string }).route
    if (route) return route
  }
  return undefined
}

/**
 * An item's display text.
 *
 * A group's label is the plain string; a leaf's is a `<Link>` wrapping it, so
 * the text has to be read through the element; reading only strings would
 * match nothing but group names.
 */
export const labelText = (item: ItemType<MenuItemType>): string => {
  const label = (item as { label?: unknown }).label
  if (typeof label === 'string') return label
  const child = (label as { props?: { children?: unknown } })?.props?.children
  return typeof child === 'string' ? child : ''
}

/**
 * The key of the menu item whose route is `pathname` or a page beneath it,
 * preferring the longest such route. Undefined when none is.
 *
 * Stricter than `findMenuKeysByPathname`, whose segment fallback matches every
 * settings path to some item because all of them share `settings`. A page the
 * menu omits — its flag off, or the data deciding it still loading — would
 * then be named as the first page in the menu.
 */
export const settingsKeyForPath = (
  pathname: string,
  routeKeyMap: Map<string, string>,
): string | undefined => {
  let best: { route: string; key: string } | undefined
  for (const [route, key] of routeKeyMap) {
    const covers = pathname === route || pathname.startsWith(`${route}/`)
    if (covers && (!best || route.length > best.route.length)) {
      best = { route, key }
    }
  }
  return best?.key
}

/**
 * The group and page names of the menu item with `key`, for showing where the
 * viewer is when the rail itself is hidden. Undefined when no item has it.
 */
export const settingsLocation = (
  items: ItemType<MenuItemType>[],
  key: string | undefined,
): { group?: string; page: string } | undefined => {
  if (!key) return undefined
  for (const item of items) {
    if (item == null) continue
    if (item.key === key) return { page: labelText(item) }
    const children = (item as { children?: ItemType<MenuItemType>[] }).children
    const child = children?.find((c) => c != null && c.key === key)
    if (child) return { group: labelText(item), page: labelText(child) }
  }
  return undefined
}

/**
 * The settings menu's items and its route→key map, built from the same helpers
 * as the app sider's so the two navs stay one kind of object rather than two.
 */
export const useSettingsMenuItems = () => {
  const { hasClaim } = useAuth()
  const { isEnabled: businessOrganizations } = useFeatureFlag(
    'business-organizations',
  )
  const { isEnabled: planningPoker } = useFeatureFlag('planning-poker')
  const { isEnabled: productManagement } = useFeatureFlag('product-management')
  const { isEnabled: incidentManagement } = useFeatureFlag(
    'incident-management',
  )
  const { isEnabled: demandManagement } = useFeatureFlag('demand-management')
  const { isEnabled: kpis } = useFeatureFlag('kpis')

  // Cheap and cached: the same query the Imports page uses, so opening it costs nothing extra.
  const { data: importDefinitions } = useGetImportDefinitionsQuery()

  // Asked only of a viewer who could open the page, since the endpoint needs the same permission.
  const { data: ownerTypes } = useGetWorkflowOwnerTypesQuery(undefined, {
    skip: !hasClaim('Permission', 'Permissions.StatusWorkflows.View'),
  })

  const items = buildSettingsMenuItems({
    // The entry checks Manage, which does not include the View the page's list needs.
    businessOrganizationTypes:
      businessOrganizations &&
      hasClaim('Permission', 'Permissions.BusinessOrganizations.View'),
    planningPoker,
    productManagement,
    incidentManagement,
    demandManagement,
    kpis,
    imports: (importDefinitions?.length ?? 0) > 0,
    workflowSchemes: (ownerTypes ?? []).some((o) => o.hasRecordTypes),
  })

  const menuItems = asGroups(
    items.reduce(
      (acc, item) => filterAndTransformMenuItem(acc, item, hasClaim),
      [] as ItemType<MenuItemType>[],
    ),
  )

  const routeKeyMap = buildRouteKeyMap(
    items.filter((item): item is Item => item != null && 'display' in item),
  )

  return { menuItems, routeKeyMap }
}

export default useSettingsMenuItems
