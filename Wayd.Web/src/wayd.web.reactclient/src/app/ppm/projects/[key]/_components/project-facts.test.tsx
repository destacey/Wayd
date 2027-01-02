import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { ProjectDetailsDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import ProjectFacts from './project-facts'

vi.mock(import('@/src/components/common/links/links-card'), () => ({
  default: () => <></>,
}))

vi.mock(
  import('@/src/app/ppm/projects/_components/scoring/project-score-card'),
  () => ({ default: () => <></> }),
)

describe('ProjectFacts', () => {
  it('shows the timeline once midnight passes on the start day', () => {
    // Arrange
    startJustBeforeMidnight(2026, 11, 11)
    const project = {
      id: 'p-1',
      key: 'PRJ-1',
      expenditureCategory: { id: 1, name: 'Capex' },
      portfolio: { id: 'pf-1', key: 7, name: 'Core Platform' },
      projectSponsors: [],
      projectOwners: [],
      projectManagers: [],
      projectMembers: [],
      strategicThemes: [],
      strategicInitiatives: [],
      start: asCalendarDate('2026-11-11'),
      end: asCalendarDate('2026-11-30'),
    } as unknown as ProjectDetailsDto
    render(<ProjectFacts project={project} />)
    const before = screen.queryByText(/^Day /)

    // Act
    passMidnight()

    // Assert
    expect(before).toBeNull()
    expect(screen.getByText(/^Day 2 of 20 /)).toBeInTheDocument()
  })
})
