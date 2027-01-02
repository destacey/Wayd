import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import HomeGreeting from './home-greeting'

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ user: { name: 'Alex Doe' } }),
}))

describe('HomeGreeting', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows the new date once midnight passes', () => {
    // Arrange
    startJustBeforeMidnight(2026, 11, 11)
    render(<HomeGreeting />)
    const before = screen.queryByText('Wednesday, November 11, 2026')

    // Act
    passMidnight()

    // Assert
    expect(before).not.toBeNull()
    expect(screen.getByText('Thursday, November 12, 2026')).toBeInTheDocument()
  })
})
