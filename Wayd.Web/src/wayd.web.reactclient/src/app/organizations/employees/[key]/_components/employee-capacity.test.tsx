import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { asCalendarDate } from '@/src/utils/calendar-date'
import EmployeeCapacity from './employee-capacity'

vi.mock(
  import('@/src/components/contexts/auth'),
  () =>
    ({
      default: () => ({ hasPermissionClaim: () => false }),
    }) as unknown as typeof import('@/src/components/contexts/auth'),
)

const mockTimeline = vi.fn()
vi.mock(
  import('@/src/components/common/timeline'),
  () =>
    ({
      WaydTimeline: (props: unknown) => {
        mockTimeline(props)
        return null
      },
    }) as unknown as typeof import('@/src/components/common/timeline'),
)

vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      WaydGrid: () => null,
    }) as unknown as typeof import('@/src/components/common/wayd-grid'),
)

vi.mock(
  import('./employee-time-away'),
  () =>
    ({
      default: () => null,
    }) as unknown as typeof import('./employee-time-away'),
)

const cards = {
  id: 'team-1',
  key: 1,
  name: 'Cards',
  code: 'CARDS',
  type: 'Team',
}

const allocations = [
  {
    id: 'allocation-1',
    team: cards,
    start: asCalendarDate('2026-03-11'),
    end: undefined,
    percent: 60,
    canManage: false,
  },
]

vi.mock(
  import('@/src/store/features/organization/employee-allocations-api'),
  () =>
    ({
      useGetEmployeeAllocationsQuery: () => ({
        data: allocations,
        isLoading: false,
        refetch: vi.fn(),
      }),
    }) as unknown as typeof import('@/src/store/features/organization/employee-allocations-api'),
)

vi.mock(
  import('@/src/store/features/organization/employee-time-away-api'),
  () =>
    ({
      useGetEmployeeTimeAwayQuery: () => ({
        data: { entries: [], workingDayHours: 8 },
        isLoading: false,
        refetch: vi.fn(),
      }),
    }) as unknown as typeof import('@/src/store/features/organization/employee-time-away-api'),
)

vi.mock(
  import('@/src/app/organizations/_components/allocations/change-allocation-form'),
  () =>
    ({
      default: () => null,
    }) as unknown as typeof import('@/src/app/organizations/_components/allocations/change-allocation-form'),
)
vi.mock(
  import('@/src/app/organizations/_components/allocations/move-allocation-form'),
  () =>
    ({
      default: () => null,
    }) as unknown as typeof import('@/src/app/organizations/_components/allocations/move-allocation-form'),
)

const allocatedToday = () =>
  screen.getByText('Allocated today').closest('.ant-statistic')?.textContent

/** The dates the timeline was last given. */
const timelineDates = () => {
  const { windowStart, windowEnd, minDate, maxDate } =
    mockTimeline.mock.calls.at(-1)![0]
  return { windowStart, windowEnd, minDate, maxDate }
}

describe('EmployeeCapacity', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it("moves today's allocation, but not the timeline, once midnight passes", () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    render(<EmployeeCapacity employeeId="employee-1" isActive />)
    const before = { allocated: allocatedToday(), dates: timelineDates() }

    // Act
    passMidnight()

    // Assert
    expect(before.allocated).toContain('0%')
    expect(allocatedToday()).toContain('60%')
    expect(timelineDates()).toEqual(before.dates)
  })
})
