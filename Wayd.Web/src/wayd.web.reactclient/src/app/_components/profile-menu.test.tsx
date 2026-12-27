import { fireEvent, render, screen } from '@testing-library/react'

const mockOpen = vi.fn()
const mockUseElevation = vi.fn()
vi.mock('../../components/contexts/elevation', () => ({
  default: () => mockUseElevation(),
}))
vi.mock('../../components/contexts/auth', () => ({
  default: () => ({ logout: vi.fn(), user: { name: 'Jane' } }),
}))
vi.mock('../../hooks', () => ({
  useFeatureFlag: () => ({ isEnabled: false }),
}))
vi.mock('next/navigation', () => ({ useRouter: () => ({ push: vi.fn() }) }))
vi.mock('./theme-manager-drawer', () => ({ default: () => null }))

import ProfileMenu from './profile-menu'

const roadmaps = { code: 'Roadmaps', name: 'Roadmaps', permission: 'a' }

const openMenu = async () => {
  render(<ProfileMenu />)
  fireEvent.click(screen.getByRole('img', { name: 'user' }))
  await screen.findByText('Sign Out')
}

describe('ProfileMenu admin access', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('opens the form for a user who can elevate', async () => {
    // Arrange
    mockUseElevation.mockReturnValue({
      availableAreas: [roadmaps],
      active: null,
      openElevation: mockOpen,
      isKnown: true,
      openElevationFor: vi.fn(),
    })
    await openMenu()

    // Act
    fireEvent.click(screen.getByText('Turn On Admin Access'))

    // Assert
    expect(mockOpen).toHaveBeenCalledTimes(1)
  })

  it.each([
    ['the user can elevate nothing', [], null],
    ['it is already on', [roadmaps], { areas: ['Roadmaps'] }],
  ])('is not offered when %s', async (_, availableAreas, active) => {
    // Arrange
    mockUseElevation.mockReturnValue({
      availableAreas,
      active,
      openElevation: mockOpen,
      openElevationFor: vi.fn(),
    })

    // Act
    await openMenu()

    // Assert
    expect(screen.queryByText('Turn On Admin Access')).toBeNull()
  })
})
