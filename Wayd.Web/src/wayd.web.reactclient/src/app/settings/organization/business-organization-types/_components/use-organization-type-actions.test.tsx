import { BusinessOrganizationTypeDto } from '@/src/services/api/wayd.schemas'
import { renderHook } from '@testing-library/react'
import useOrganizationTypeActions from './use-organization-type-actions'

const mockHasPermissionClaim = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
}))

vi.mock(
  '@/src/store/features/organizations/business-organizations-api',
  () => ({
    useSetBusinessOrganizationTypeActiveMutation: () => [vi.fn()],
    useDeleteBusinessOrganizationTypeMutation: () => [vi.fn()],
  }),
)

vi.mock('./organization-type-form', () => ({ default: () => null }))
vi.mock('@/src/components/common/forms/confirm-form', () => ({
  default: () => null,
}))

const organizationType = (
  overrides: Partial<BusinessOrganizationTypeDto> = {},
): BusinessOrganizationTypeDto => ({
  id: 'cat-1',
  name: 'Flow',
  order: 1,
  isActive: true,
  organizationCount: 0,
  ...overrides,
})

const keysFor = (c: BusinessOrganizationTypeDto) =>
  renderHook(() => useOrganizationTypeActions())
    .result.current.getActionItems(c)
    .map((item) => item?.key)

describe('useOrganizationTypeActions', () => {
  beforeEach(() => {
    mockHasPermissionClaim.mockReset()
    mockHasPermissionClaim.mockReturnValue(true)
  })

  it('offers nothing without permission to manage business organizations', () => {
    mockHasPermissionClaim.mockReturnValue(false)

    expect(keysFor(organizationType())).toEqual([])
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.BusinessOrganizations.Manage',
    )
  })

  it('offers Delete only while no organization has the type', () => {
    expect(keysFor(organizationType({ organizationCount: 0 }))).toContain(
      'delete',
    )
    expect(keysFor(organizationType({ organizationCount: 2 }))).not.toContain(
      'delete',
    )
  })

  it('offers Deactivate on an active type and Activate on an inactive one', () => {
    expect(keysFor(organizationType({ isActive: true }))).toContain(
      'deactivate',
    )
    expect(keysFor(organizationType({ isActive: false }))).toEqual(
      expect.arrayContaining(['activate']),
    )
    expect(keysFor(organizationType({ isActive: false }))).not.toContain(
      'deactivate',
    )
  })
})
