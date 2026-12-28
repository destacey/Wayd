import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { toInstant } from '@/src/utils/instant'

const mockOpen = vi.fn()
const mockUseElevation = vi.fn()
vi.mock('@/src/components/contexts/elevation', () => ({
  default: () => mockUseElevation(),
}))

const mockMessage = { success: vi.fn(), error: vi.fn() }
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => mockMessage,
}))

const mockEnd = vi.fn()
vi.mock('@/src/store/features/user-management/elevation-api', () => ({
  useEndElevationMutation: () => [mockEnd, { isLoading: false }],
}))

import ElevationIndicator, { timeLeftText } from './elevation-indicator'

const areas = [
  { code: 'Roadmaps', name: 'Roadmaps', permission: 'a' },
  { code: 'DemandManagement', name: 'Demand Management', permission: 'b' },
]

const arrange = (active: string[]) =>
  mockUseElevation.mockReturnValue({
    availableAreas: areas,
    active: active.length
      ? {
          areas: active,
          endsAt: toInstant(new Date(Date.now() + 90 * 60_000 - 5_000)),
        }
      : null,
    openElevation: mockOpen,
    isKnown: true,
    openElevationFor: vi.fn(),
  })

describe('ElevationIndicator', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('shows nothing while admin access is off', () => {
    // Arrange
    arrange([])

    // Act
    const { container } = render(<ElevationIndicator />)

    // Assert
    expect(container).toBeEmptyDOMElement()
  })

  it('names the areas and time left, and ends the access', async () => {
    // Arrange
    arrange(['DemandManagement'])
    mockEnd.mockReturnValue({ unwrap: () => Promise.resolve() })
    render(<ElevationIndicator />)

    // Act
    fireEvent.click(
      screen.getByRole('button', { name: 'Admin access is on, 1h 30m left' }),
    )
    expect(await screen.findByText('Demand Management')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'End Now' }))

    // Assert
    await waitFor(() =>
      expect(mockMessage.success).toHaveBeenCalledWith('Admin access is off.'),
    )
    expect(mockEnd).toHaveBeenCalledTimes(1)
  })

  it('says so when ending fails', async () => {
    // Arrange
    arrange(['Roadmaps', 'DemandManagement'])
    mockEnd.mockReturnValue({ unwrap: () => Promise.reject(new Error('no')) })
    render(<ElevationIndicator />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: /Admin access is on/ }))
    fireEvent.click(await screen.findByRole('button', { name: 'End Now' }))

    // Assert
    await waitFor(() => expect(mockMessage.error).toHaveBeenCalled())
    expect(screen.queryByRole('button', { name: 'Add Areas' })).toBeNull()
  })

  it.each([
    [1_000, '1m'],
    [59 * 60_000 + 1, '1h'],
    [4 * 3_600_000, '4h'],
    [-5_000, '1m'],
  ])('words %d ms left as %s', (ms, expected) => {
    expect(timeLeftText(ms)).toBe(expected)
  })
})
