import { BusinessOrganizationLevelLabelDto } from '@/src/services/api/wayd.schemas'
import { renderHook } from '@testing-library/react'
import useLevelLabelActions from './use-level-label-actions'

const mockHasPermissionClaim = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
}))

vi.mock(
  '@/src/store/features/organizations/business-organizations-api',
  () => ({
    useSetBusinessOrganizationLevelLabelActiveMutation: () => [vi.fn()],
    useDeleteBusinessOrganizationLevelLabelMutation: () => [vi.fn()],
  }),
)

vi.mock('./level-label-form', () => ({ default: () => null }))
vi.mock('@/src/components/common/forms/confirm-form', () => ({
  default: () => null,
}))

const label = (
  overrides: Partial<BusinessOrganizationLevelLabelDto> = {},
): BusinessOrganizationLevelLabelDto => ({
  id: 'cat-1',
  name: 'Flow',
  order: 0,
  isActive: true,
  organizationCount: 0,
  ...overrides,
})

const keysFor = (c: BusinessOrganizationLevelLabelDto) =>
  renderHook(() => useLevelLabelActions())
    .result.current.getActionItems(c)
    .map((item) => item?.key)

describe('useLevelLabelActions', () => {
  beforeEach(() => {
    mockHasPermissionClaim.mockReset()
    mockHasPermissionClaim.mockReturnValue(true)
  })

  it('offers nothing without permission to manage business organizations', () => {
    mockHasPermissionClaim.mockReturnValue(false)

    expect(keysFor(label())).toEqual([])
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.BusinessOrganizations.Manage',
    )
  })

  it('offers Delete only while no organization has the label', () => {
    expect(keysFor(label({ organizationCount: 0 }))).toContain('delete')
    expect(keysFor(label({ organizationCount: 2 }))).not.toContain('delete')
  })

  it('offers Deactivate on an active label and Activate on an inactive one', () => {
    expect(keysFor(label({ isActive: true }))).toContain('deactivate')
    expect(keysFor(label({ isActive: false }))).toEqual(
      expect.arrayContaining(['activate']),
    )
    expect(keysFor(label({ isActive: false }))).not.toContain('deactivate')
  })
})
