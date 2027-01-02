import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { ProgramDetailsDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import ProgramOverview from './program-overview'

// The charts and the attention list have their own suites.
vi.mock(import('../../../_components/breakdown-pie'), () => ({
  default: () => <></>,
}))
vi.mock(import('../../../_components/projects-needing-attention-card'), () => ({
  default: () => <></>,
}))

describe('ProgramOverview', () => {
  it('adds the year to the dates once midnight passes into the next one', () => {
    // Arrange
    startJustBeforeMidnight(2026, 12, 31)
    const program = {
      id: 'pg-1',
      start: asCalendarDate('2026-01-05'),
      end: asCalendarDate('2027-03-31'),
    } as ProgramDetailsDto
    render(
      <ProgramOverview
        program={program}
        projects={[]}
        projectsLoading={false}
        onNavigateToSection={vi.fn()}
      />,
    )
    const before = screen.queryByText('Jan 5')

    // Act
    passMidnight()

    // Assert
    expect(before).not.toBeNull()
    expect(screen.getByText('Jan 5, 2026')).toBeInTheDocument()
  })
})
