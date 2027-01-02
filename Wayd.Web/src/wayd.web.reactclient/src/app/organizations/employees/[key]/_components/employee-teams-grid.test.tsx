import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { asCalendarDate } from '@/src/utils/calendar-date'
import EmployeeTeamsGrid from './employee-teams-grid'

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: () => ({ isEnabled: true, isLoading: false }),
}))

// The grid has its own suites; what belongs here is the rows it is given.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      WaydGrid: ({ data }: { data: { allocation: number }[] }) => (
        <div>{`Allocated ${data[0].allocation}%`}</div>
      ),
    }) as unknown as typeof import('@/src/components/common/wayd-grid'),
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

const memberships = [{ employee: { id: 'employee-1' }, team: cards, roles: [] }]

vi.mock(
  import('@/src/store/features/organization/employee-allocations-api'),
  () =>
    ({
      useGetEmployeeAllocationsQuery: () => ({ data: allocations }),
    }) as unknown as typeof import('@/src/store/features/organization/employee-allocations-api'),
)

vi.mock(
  import('@/src/store/features/organization/team-members-api'),
  () =>
    ({
      useGetEmployeeTeamMembershipsQuery: () => ({
        data: memberships,
        isLoading: false,
        refetch: vi.fn(),
      }),
    }) as unknown as typeof import('@/src/store/features/organization/team-members-api'),
)

vi.mock(
  import('@/src/store/features/organization/team-member-roles-api'),
  () =>
    ({
      useGetTeamMemberRolesQuery: () => ({ data: [] }),
    }) as unknown as typeof import('@/src/store/features/organization/team-member-roles-api'),
)

describe('EmployeeTeamsGrid', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it("shows the new day's allocation once midnight passes", () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    render(<EmployeeTeamsGrid employeeId="employee-1" />)
    const before = screen.queryByText('Allocated 0%')

    // Act
    passMidnight()

    // Assert
    expect(before).not.toBeNull()
    expect(screen.getByText('Allocated 60%')).toBeInTheDocument()
  })
})
