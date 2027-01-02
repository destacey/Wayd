import { act, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import {
  cycleTime,
  metricSet,
} from '@/src/components/common/metrics/metric-set/test-data'
import type { MetricSetDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { CycleTimeReport, EmployeeCycleTimeReport } from './cycle-time-report'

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
let mockMetricSet: MetricSetDto | undefined
let mockMetricSetLoading: boolean
let mockTeamQueryArgs: { from?: string; to?: string } | undefined
vi.mock(
  import('@/src/store/features/common/metrics-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetMetricSetQuery: (() => ({
      data: mockMetricSet,
      isLoading: mockMetricSetLoading,
    })) as unknown as typeof import('@/src/store/features/common/metrics-api').useGetMetricSetQuery,
  }),
)

vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetTeamCycleTimeWorkItemsQuery: ((args: typeof mockTeamQueryArgs) => {
      mockTeamQueryArgs = args
      return {
        data: mockData,
        isFetching: false,
        error: mockError,
        refetch: vi.fn(),
      }
    }) as unknown as typeof import('@/src/store/features/organizations/team-api').useGetTeamCycleTimeWorkItemsQuery,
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
    mockMetricSet = undefined
    mockMetricSetLoading = false
    mockTeamQueryArgs = undefined
  })

  it('charts the average by default, and the median once chosen', async () => {
    // Arrange
    mockData = { workItems: [] }
    render(<CycleTimeReport teamCode="ATL" teamId="team-1" />)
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
    render(<CycleTimeReport teamCode="ATL" teamId="team-1" />)

    // Assert
    expect(
      screen.getByText('The end date must not be before the start date.'),
    ).toBeInTheDocument()
  })

  it('shows its own message for a server error', () => {
    // Arrange
    mockError = refused({ status: 500, detail: 'SqlException: timeout' })

    // Act
    render(<CycleTimeReport teamCode="ATL" teamId="team-1" />)

    // Assert
    expect(screen.getByText('Error loading work items')).toBeInTheDocument()
    expect(screen.queryByText('SqlException: timeout')).not.toBeInTheDocument()
  })

  it("starts on the team's cycle time settings", () => {
    // Arrange
    mockData = { workItems: [] }
    mockMetricSet = metricSet({
      metrics: [
        cycleTime({
          sampling: {
            statistic: 'Median',
            percentile: 85,
            outlierMethod: 'Forecasting',
          },
        }),
      ],
    })

    // Act
    render(<CycleTimeReport teamCode="ATL" teamId="team-1" />)

    // Assert
    expect(screen.getByTestId('chart')).toHaveTextContent('Median')
    expect(screen.getByRole('spinbutton')).toHaveValue('85')
    expect(screen.getByTitle('Forecasting')).toBeInTheDocument()
  })

  it("waits for the team's metric set before setting its controls", () => {
    // Arrange
    mockData = { workItems: [] }
    mockMetricSetLoading = true

    // Act
    render(<CycleTimeReport teamCode="ATL" teamId="team-1" />)

    // Assert
    expect(screen.queryByRole('spinbutton')).not.toBeInTheDocument()
    expect(mockTeamQueryArgs).toBeUndefined()
  })

  it("asks for the team's window, ending today in the team's zone", () => {
    // Arrange
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-20T12:00:00Z'))
    mockData = { workItems: [] }
    mockMetricSet = metricSet({
      metrics: [cycleTime({ window: { length: 30, unit: 'Days' } })],
    })

    try {
      // Act
      render(
        <CycleTimeReport
          teamCode="ATL"
          teamId="team-1"
          timeZone="Pacific/Auckland"
        />,
      )

      // Assert
      expect(mockTeamQueryArgs).toMatchObject({
        from: '2026-11-22',
        to: '2026-12-21',
      })
    } finally {
      vi.useRealTimers()
    }
  })

  it("moves its shortcuts, but not the range, once midnight passes in the report's zone", async () => {
    // Arrange
    // 10:59:30 UTC is half a minute before 11 March in Auckland (UTC+13).
    vi.useFakeTimers({
      now: new Date('2026-03-10T10:59:30Z'),
      toFake: ['Date', 'setInterval', 'clearInterval'],
    })
    onTestFinished(() => {
      vi.useRealTimers()
    })
    mockData = {
      workItems: [],
      from: '2026-02-08',
      to: '2026-03-10',
      timeZone: 'Pacific/Auckland',
    }
    render(
      <CycleTimeReport
        teamCode="ATL"
        teamId="team-1"
        start={{
          range: [asCalendarDate('2026-02-08'), asCalendarDate('2026-03-10')],
        }}
      />,
    )

    // Act
    act(() => vi.advanceTimersByTime(60_000))
    const afterMidnight = mockTeamQueryArgs
    await userEvent.click(screen.getAllByRole('textbox')[0])
    await userEvent.click(await screen.findByText('Last 30 Days'))

    // Assert
    expect(afterMidnight).toMatchObject({
      from: '2026-02-08',
      to: '2026-03-10',
    })
    expect(mockTeamQueryArgs).toMatchObject({
      from: '2026-02-09',
      to: '2026-03-11',
    })
  })

  it('leaves the range to the API for a team with no time zone', () => {
    // Arrange
    mockData = { workItems: [] }
    mockMetricSet = metricSet({ metrics: [cycleTime()] })

    // Act
    render(<CycleTimeReport teamCode="ATL" teamId="team-1" />)

    // Assert
    expect(mockTeamQueryArgs).toMatchObject({ from: undefined, to: undefined })
  })

  it("lets a link's settings win over the team's", () => {
    // Arrange
    mockData = { workItems: [] }
    mockMetricSet = metricSet({
      metrics: [
        cycleTime({
          sampling: {
            statistic: 'Median',
            percentile: 85,
            outlierMethod: 'Forecasting',
          },
        }),
      ],
    })

    // Act
    render(
      <CycleTimeReport
        teamCode="ATL"
        teamId="team-1"
        start={{ statistic: 'Average' }}
      />,
    )

    // Assert
    expect(screen.getByTestId('chart')).toHaveTextContent('Average')
    expect(screen.getByRole('spinbutton')).toHaveValue('85')
  })
})

describe('EmployeeCycleTimeReport', () => {
  it("starts on the cycle time metric's defaults", () => {
    // Act
    render(<EmployeeCycleTimeReport employeeId="employee-1" />)

    // Assert
    expect(screen.getByRole('spinbutton')).toHaveValue('100')
    expect(screen.getByTitle('Balanced')).toBeInTheDocument()
    expect(screen.getByTitle('Average')).toBeInTheDocument()
  })
})
