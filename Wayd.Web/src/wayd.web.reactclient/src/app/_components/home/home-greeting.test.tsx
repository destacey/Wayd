import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import HomeGreeting from './home-greeting'

vi.mock(
  import('@/src/components/contexts/auth'),
  () =>
    ({
      default: () => ({ user: { name: 'Alex Doe' } }),
    }) as unknown as typeof import('@/src/components/contexts/auth'),
)

describe('HomeGreeting', () => {
  it('shows the new date and greeting once midnight passes', () => {
    // Arrange
    startJustBeforeMidnight(2026, 11, 11)
    render(<HomeGreeting />)
    const before = {
      greeting: screen.queryByText('Good evening, Alex'),
      date: screen.queryByText('Wednesday, November 11, 2026'),
    }

    // Act
    passMidnight()

    // Assert
    expect(before.greeting).not.toBeNull()
    expect(before.date).not.toBeNull()
    expect(screen.getByText('Good morning, Alex')).toBeInTheDocument()
    expect(screen.getByText('Thursday, November 12, 2026')).toBeInTheDocument()
  })
})
