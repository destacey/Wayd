import { renderHook } from '@testing-library/react'
import type { ItemType, MenuItemType } from 'antd/es/menu/interface'

const mockAuth = { employeeId: 'emp-1' as string | null }

/** Feature flags the menu reads, keyed by flag name; any flag not set is off. */
const mockFlags: Record<string, boolean> = {}

/**
 * Claims the signed-in user holds. `null` means "every claim", which is what most cases want; a set
 * narrows it so a test can prove which permission actually guards an entry.
 */
const mockClaims: { held: Set<string> | null } = { held: null }

vi.mock('../../../components/contexts/auth', () => ({
  default: () => ({
    hasClaim: (_type: string, value: string) =>
      mockClaims.held === null || mockClaims.held.has(value),
  }),
}))

vi.mock('../../../hooks', () => ({
  useFeatureFlag: (flag: string) => ({
    isEnabled: mockFlags[flag] ?? false,
    isLoading: false,
  }),
  useLinkedEmployee: () => ({
    employeeId: mockAuth.employeeId,
    hasLinkedEmployee: mockAuth.employeeId !== null,
  }),
}))

import useAppMenuItems from './use-app-menu-items'

/**
 * Recursively collects every menu key, including nested section children. Keys rather than labels:
 * leaf labels are rendered as `<Link>` elements, so only section headers carry a plain string.
 */
function keysOf(items: ItemType<MenuItemType>[]): string[] {
  return items.flatMap((item) => {
    if (item == null) return []
    const self = item.key != null ? [String(item.key)] : []
    const children =
      'children' in item && Array.isArray(item.children)
        ? keysOf(item.children as ItemType<MenuItemType>[])
        : []
    return [...self, ...children]
  })
}

describe('useAppMenuItems', () => {
  beforeEach(() => {
    mockAuth.employeeId = 'emp-1'
    for (const flag of Object.keys(mockFlags)) delete mockFlags[flag]
    mockClaims.held = null
  })

  it('includes the Projects Dashboard when the account is linked to an employee', () => {
    const { result } = renderHook(() => useAppMenuItems())

    expect(keysOf(result.current.menuItems)).toContain(
      'ppm.dashboards.projects',
    )
  })

  it('keeps the Projects Dashboard when the account has no linked employee', () => {
    // The dashboard's Person scope works without an employee record of one's own.
    mockAuth.employeeId = null

    const { result } = renderHook(() => useAppMenuItems())
    const keys = keysOf(result.current.menuItems)

    expect(keys).toContain('ppm.dashboards.projects')
    expect(keys).toContain('ppm.portfolios')
    expect(keys).toContain('ppm.projects')
  })

  it.each([
    ['on, for a viewer', true, 'Permissions.BusinessOrganizations.View', true],
    ['off', false, 'Permissions.BusinessOrganizations.View', false],
    ['on, without permission', true, 'Permissions.Teams.View', false],
  ])(
    'offers Business Organizations with its flag %s: %s',
    (_, flag, claim, offered) => {
      // Arrange
      mockFlags['business-organizations'] = flag
      mockClaims.held = new Set([claim])

      // Act
      const { result } = renderHook(() => useAppMenuItems())

      // Assert
      const keys = keysOf(result.current.menuItems)
      expect(keys.includes('org.business-organizations')).toBe(offered)
      expect(keys).toContain('org.employees')
    },
  )

  it('omits Product Management while its feature flag is off', () => {
    const { result } = renderHook(() => useAppMenuItems())

    expect(keysOf(result.current.menuItems)).not.toContain('product.products')
  })

  it('includes Product Management when its feature flag is on', () => {
    // The whole section is gated, not just its pages: the API 404s until the module is enabled, so
    // offering the menu entry would lead somewhere that does not answer.
    mockFlags['product-management'] = true

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product')
    expect(keys).toContain('product.products')
  })

  it('omits Demand Management while its feature flag is off', () => {
    // Arrange — every flag is off by default

    // Act
    const { result } = renderHook(() => useAppMenuItems())

    // Assert
    const keys = keysOf(result.current.menuItems)
    expect(keys).not.toContain('demand')
    expect(keys).not.toContain('demand.requests')
  })

  it('includes Requests for a signed-in user holding no permission once the flag is on', () => {
    // Arrange — the list shows what the server lets the reader see, which View widens but does not decide
    mockFlags['demand-management'] = true
    mockClaims.held = new Set()

    // Act
    const { result } = renderHook(() => useAppMenuItems())

    // Assert
    expect(keysOf(result.current.menuItems)).toContain('demand.requests')
    expect(keysOf(result.current.menuItems)).toContain('demand.desks')
  })

  it('offers Submit a Request and My Requests to a linked employee holding no permission', () => {
    // Arrange — submitting and following your own requests need no claim
    mockFlags['demand-management'] = true
    mockClaims.held = new Set()

    // Act
    const { result } = renderHook(() => useAppMenuItems())

    // Assert
    expect(keysOf(result.current.menuItems)).toContain('demand.submit')
    expect(keysOf(result.current.menuItems)).toContain('demand.my-requests')
  })

  it('withholds Submit a Request and My Requests from an account with no linked employee', () => {
    // Arrange — submitting needs an employee to be the submitter
    mockFlags['demand-management'] = true
    mockAuth.employeeId = null

    // Act
    const { result } = renderHook(() => useAppMenuItems())

    // Assert
    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('demand.requests')
    expect(keys).not.toContain('demand.submit')
    expect(keys).not.toContain('demand.my-requests')
  })

  it('omits Versions while the Product Management flag is off', () => {
    // Versions ride the same module flag as the catalog: one module answers for both, and its
    // endpoints 404 together.
    const { result } = renderHook(() => useAppMenuItems())

    expect(keysOf(result.current.menuItems)).not.toContain('product.versions')
  })

  it('includes Versions alongside Products when the flag is on', () => {
    mockFlags['product-management'] = true

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product')
    expect(keys).toContain('product.products')
    expect(keys).toContain('product.versions')
  })

  it('guards Releases on its own permission, not the Delivery one', () => {
    // Releases carry Permissions.Releases.* rather than Delivery's: whoever drafts a release is
    // often not whoever records that the pipeline ran. Someone holding only the Delivery claim sees
    // the engineering records and not the announcement.
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.Delivery.View'])

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product.versions')
    expect(keys).not.toContain('product.releases')
  })

  it('includes Releases for someone holding only the Releases permission', () => {
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.Releases.View'])

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product.releases')
    // The section survives on the Releases claim alone, with the engineering records left out.
    expect(keys).toContain('product')
    expect(keys).not.toContain('product.versions')
  })

  it('includes Delivery for someone holding the Delivery permission', () => {
    // The section's overview reads version records, so it follows the Delivery claim rather than
    // the catalog one.
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.Delivery.View'])

    const { result } = renderHook(() => useAppMenuItems())

    expect(keysOf(result.current.menuItems)).toContain('product.delivery')
  })

  it('withholds Delivery from someone who can only see the catalog', () => {
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.Products.View'])

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product.products')
    expect(keys).not.toContain('product.delivery')
  })

  it('guards Rollout on Delivery, not the environment permission', () => {
    // Rollout is the deployment record read by environment, so it follows the deployments it reads.
    // Someone who may define targets need not be able to see what shipped to them.
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.DeploymentEnvironments.View'])

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product.environments')
    expect(keys).not.toContain('product.rollout')
  })

  it('includes Rollout for someone holding the Delivery permission', () => {
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.Delivery.View'])

    const { result } = renderHook(() => useAppMenuItems())

    expect(keysOf(result.current.menuItems)).toContain('product.rollout')
  })

  it('guards Environments on the environment permission, not the Delivery one', () => {
    // Environments keep their own claim: recording that a deployment ran and defining the targets
    // it can run into are separate rights.
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.Delivery.View'])

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product.deployments')
    expect(keys).not.toContain('product.environments')
  })

  it('includes Environments for someone holding only the environment permission', () => {
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.DeploymentEnvironments.View'])

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product.environments')
    // The section survives on the environment claim alone.
    expect(keys).toContain('product')
    expect(keys).not.toContain('product.deployments')
  })

  it('guards Versions on its own permission, not the catalog one', () => {
    // One section, but not one permission: someone who can see products need not be able to see
    // delivery records, and offering the entry anyway leads to a page that refuses them.
    mockFlags['product-management'] = true
    mockClaims.held = new Set(['Permissions.Products.View'])

    const { result } = renderHook(() => useAppMenuItems())

    const keys = keysOf(result.current.menuItems)
    expect(keys).toContain('product.products')
    expect(keys).not.toContain('product.versions')
    // The section survives, because Products still passes.
    expect(keys).toContain('product')
  })

  it('keys every child under the section it is rendered in', () => {
    // `findMenuKeysByPathname` opens the section named by the part of a key before the first dot, so
    // a child keyed outside its parent asks to open a section that is not in the tree — and antd
    // renders the item selected with its parent collapsed. Asserted over the whole tree so a new
    // entry is covered without a test of its own.
    mockFlags['business-organizations'] = true
    mockFlags['product-management'] = true
    mockFlags['planning-poker'] = true
    mockFlags['story-maps'] = true
    mockFlags['demand-management'] = true

    const { result } = renderHook(() => useAppMenuItems())

    const mismatches: string[] = []
    const walk = (
      items: ItemType<MenuItemType>[],
      parentKey: string | null,
    ) => {
      for (const item of items) {
        if (item == null || item.key == null) continue
        const key = String(item.key)
        // Dividers carry synthetic keys that name no route and open nothing.
        const isDivider = 'type' in item && item.type === 'divider'

        if (parentKey && !isDivider && key.split('.')[0] !== parentKey) {
          mismatches.push(`${key} is inside ${parentKey}`)
        }

        if ('children' in item && Array.isArray(item.children)) {
          walk(item.children as ItemType<MenuItemType>[], key)
        }
      }
    }
    walk(result.current.menuItems, null)

    expect(mismatches).toEqual([])
  })
})
