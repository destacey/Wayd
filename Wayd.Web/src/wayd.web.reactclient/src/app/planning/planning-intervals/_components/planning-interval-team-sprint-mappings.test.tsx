import { render, screen } from '@testing-library/react'
import { PlanningIntervalDetailsDto } from '@/src/services/api/wayd.schemas'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { asCalendarDate } from '@/src/utils/calendar-date'
import PlanningIntervalTeamSprintMappings from './planning-interval-team-sprint-mappings'

vi.mock(
  import('@/src/components/contexts/auth'),
  () =>
    ({
      default: () => ({ hasPermissionClaim: () => false }),
    }) as unknown as typeof import('@/src/components/contexts/auth'),
)

vi.mock(
  import('@/src/components/contexts/theme'),
  () =>
    ({
      default: () => ({ token: { colorPrimary: 'red' } }),
    }) as unknown as typeof import('@/src/components/contexts/theme'),
)

vi.mock(
  import('./configure-team-sprint-mappings-form'),
  () =>
    ({
      default: () => null,
    }) as unknown as typeof import('./configure-team-sprint-mappings-form'),
)

const teams = [
  { id: 'team-1', key: 1, name: 'Cards', code: 'CARDS', type: 'Team' },
]

const iterations = [
  {
    id: 'i-1',
    name: 'Iteration 1',
    start: asCalendarDate('2026-03-01'),
    end: asCalendarDate('2026-03-10'),
    sprints: [],
  },
  {
    id: 'i-2',
    name: 'Iteration 2',
    start: asCalendarDate('2026-03-11'),
    end: asCalendarDate('2026-03-24'),
    sprints: [],
  },
]

vi.mock(
  import('@/src/store/features/planning/planning-interval-api'),
  () =>
    ({
      useGetPlanningIntervalTeamsQuery: () => ({
        data: teams,
        isLoading: false,
      }),
      useGetIterationSprintsQuery: () => ({
        data: iterations,
        isLoading: false,
      }),
    }) as unknown as typeof import('@/src/store/features/planning/planning-interval-api'),
)

const isHighlighted = (name: RegExp) =>
  screen
    .getByRole('columnheader', { name })
    .style.borderTop.includes('2px solid')

describe('PlanningIntervalTeamSprintMappings', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it('highlights the next iteration once midnight passes into it', () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    render(
      <PlanningIntervalTeamSprintMappings
        planningInterval={{ id: 'pi-1', key: 1 } as PlanningIntervalDetailsDto}
      />,
    )
    const before = [isHighlighted(/Iteration 1/), isHighlighted(/Iteration 2/)]

    // Act
    passMidnight()

    // Assert
    expect(before).toEqual([true, false])
    expect([
      isHighlighted(/Iteration 1/),
      isHighlighted(/Iteration 2/),
    ]).toEqual([false, true])
  })
})
