import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { StrategicInitiativeDetailsDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import StrategicInitiativeFacts from './strategic-initiative-facts'

vi.mock(import('@/src/components/common/links/links-card'), () => ({
  default: () => <></>,
}))

describe('StrategicInitiativeFacts', () => {
  it('shows the timeline once midnight passes on the start day', () => {
    // Arrange
    startJustBeforeMidnight(2026, 11, 11)
    const strategicInitiative = {
      id: 'si-1',
      key: 4,
      name: 'Atlas',
      status: { id: 1, name: 'Active' },
      portfolio: { id: 'pf-1', key: 7, name: 'Core Platform' },
      strategicInitiativeSponsors: [],
      strategicInitiativeOwners: [],
      start: asCalendarDate('2026-11-11'),
      end: asCalendarDate('2026-11-30'),
    } as unknown as StrategicInitiativeDetailsDto
    render(
      <StrategicInitiativeFacts strategicInitiative={strategicInitiative} />,
    )
    const before = screen.queryByText(/^Day /)

    // Act
    passMidnight()

    // Assert
    expect(before).toBeNull()
    expect(screen.getByText(/^Day 2 of 20 /)).toBeInTheDocument()
  })
})
