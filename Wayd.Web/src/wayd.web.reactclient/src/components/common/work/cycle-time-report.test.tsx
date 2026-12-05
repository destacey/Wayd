import { render, screen } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-response-error'
import { CycleTimeReport } from './cycle-time-report'

// The chart and grid have their own suites; this one is about the error alert.
vi.mock(import('.'), async (importOriginal) => ({
  ...(await importOriginal()),
  CycleTimeAnalysisChart: (() =>
    null) as unknown as typeof import('.').CycleTimeAnalysisChart,
  WorkItemsGrid: (() => null) as unknown as typeof import('.').WorkItemsGrid,
}))

let mockError: unknown
vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetTeamCycleTimeWorkItemsQuery: (() => ({
      data: undefined,
      isFetching: false,
      error: mockError,
      refetch: vi.fn(),
    })) as unknown as typeof import('@/src/store/features/organizations/team-api').useGetTeamCycleTimeWorkItemsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/organizations/employee-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetEmployeeCycleTimeWorkItemsQuery: (() => ({
      data: undefined,
      isFetching: false,
      error: undefined,
      refetch: vi.fn(),
    })) as unknown as typeof import('@/src/store/features/organizations/employee-api').useGetEmployeeCycleTimeWorkItemsQuery,
  }),
)

const refused = (
  problem: Pick<ApiResponseError, 'status' | 'detail' | 'errors'>,
): ApiResponseError => ({
  kind: 'api-response',
  url: '/api/organization/teams/ATL/cycle-time-work-items',
  headers: {},
  ...problem,
})

describe('CycleTimeReport', () => {
  beforeEach(() => {
    mockError = undefined
  })

  it('shows why the API refused the date range', () => {
    // Arrange
    mockError = refused({
      status: 422,
      detail: 'See the errors property for details.',
      errors: { '': ['The end date must not be before the start date.'] },
    })

    // Act
    render(<CycleTimeReport teamCode="ATL" />)

    // Assert
    expect(
      screen.getByText('The end date must not be before the start date.'),
    ).toBeInTheDocument()
  })

  it('shows its own message for a server error', () => {
    // Arrange
    mockError = refused({ status: 500, detail: 'SqlException: timeout' })

    // Act
    render(<CycleTimeReport teamCode="ATL" />)

    // Assert
    expect(screen.getByText('Error loading work items')).toBeInTheDocument()
    expect(screen.queryByText('SqlException: timeout')).not.toBeInTheDocument()
  })
})
