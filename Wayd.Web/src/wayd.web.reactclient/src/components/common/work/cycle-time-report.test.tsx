import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import { CycleTimeReport } from './cycle-time-report'

// The chart and grid have their own suites; this one is about the controls and
// the error alert. The chart shows only the statistic it was given.
vi.mock(import('.'), async (importOriginal) => ({
  ...(await importOriginal()),
  CycleTimeAnalysisChart: (({ statistic }: { statistic: string }) => (
    <div data-testid="chart">{statistic}</div>
  )) as unknown as typeof import('.').CycleTimeAnalysisChart,
  WorkItemsGrid: (() => null) as unknown as typeof import('.').WorkItemsGrid,
}))

let mockError: unknown
let mockData: unknown
vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetTeamCycleTimeWorkItemsQuery: (() => ({
      data: mockData,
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
    mockData = undefined
  })

  it('charts the average by default, and the median once chosen', async () => {
    // Arrange
    mockData = { workItems: [] }
    render(<CycleTimeReport teamCode="ATL" />)
    expect(screen.getByTestId('chart')).toHaveTextContent('Average')

    // Act
    await userEvent.click(screen.getByRole('combobox', { name: 'Statistic' }))
    await userEvent.click(within(document.body).getAllByTitle('Median').at(-1)!)

    // Assert
    expect(screen.getByTestId('chart')).toHaveTextContent('Median')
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
