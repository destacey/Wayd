import { render, screen, within } from '@testing-library/react'
import {
  MetricSetDto,
  MetricSetMetricDto,
  SizingMethod,
  TeamCadenceMetricsDto,
  TeamCadencePeriodDto,
} from '@/src/services/api/wayd.schemas'
import {
  TeamCadenceMetricsReport,
  TeamCadenceMetricsReportView,
  TeamCadenceMetricsReportViewProps,
} from './team-cadence-metrics-report'
import { useGetMetricSetQuery } from '@/src/store/features/common/metrics-api'
import { useGetTeamCadenceMetricsQuery } from '@/src/store/features/organizations/team-api'
import { asCalendarDate, type CalendarDate } from '@/src/utils/calendar-date'

vi.mock('@/src/store/features/organizations/team-api', () => ({
  useGetTeamCadenceMetricsQuery: vi.fn(),
}))

vi.mock('@/src/store/features/common/metrics-api', async (importOriginal) => ({
  ...(await importOriginal<
    typeof import('@/src/store/features/common/metrics-api')
  >()),
  useGetMetricSetQuery: vi.fn(),
}))

const reading = (
  code: string,
  length: number,
  windowIsDefault = false,
): MetricSetMetricDto => ({
  code,
  name: code,
  description: '',
  kind: 'Count',
  unit: { label: null, countsInSizing: true, followsSizing: true },
  showOnHome: false,
  applies: true,
  window: { length, unit: 'Periods' },
  windowIsDefault,
  windowSetting: {
    unit: 'Periods',
    minLength: 3,
    maxLength: 12,
    defaultLength: 6,
    followsSprintWindow: true,
  },
  sampling: null,
  samplingIsDefault: true,
})

const showsMetricSet = (...metrics: MetricSetMetricDto[]) =>
  vi.mocked(useGetMetricSetQuery).mockReturnValue({
    data: {
      subjectType: 'organization.team',
      subjectId: 'team-1',
      name: 'Platform Core',
      canManage: false,
      isDefault: false,
      metrics,
      available: [],
    } satisfies MetricSetDto,
    isLoading: false,
  } as unknown as ReturnType<typeof useGetMetricSetQuery>)

// The chart needs a canvas; the table carries the same figures.
vi.mock('./team-cadence-velocity-chart', () => ({
  default: () => <div data-testid="velocity-chart" />,
}))

const period = (
  start: CalendarDate,
  end: CalendarDate,
  overrides: Partial<TeamCadencePeriodDto> = {},
): TeamCadencePeriodDto => ({
  start,
  end,
  sizingMethod: SizingMethod.StoryPoints,
  isPartial: false,
  isCurrent: false,
  inAverages: true,
  inEstimateAverages: true,
  completedCount: 4,
  completedEstimate: 21,
  unestimatedCount: 1,
  ...overrides,
})

const createMetrics = (
  overrides: Partial<TeamCadenceMetricsDto> = {},
): TeamCadenceMetricsDto => ({
  teamId: 'team-1',
  periodWindow: 7,
  defaultPeriodWindow: 7,
  cadenceWeeks: 2,
  sizingMethod: SizingMethod.StoryPoints,
  byCount: { average: 4, min: 4, max: 4, standardDeviation: 0, periods: 1 },
  byEstimate: {
    average: 24.4,
    min: 21,
    max: 28,
    standardDeviation: 3.5,
    periods: 2,
  },
  periods: [
    period(asCalendarDate('2026-10-12'), asCalendarDate('2026-10-25'), {
      isCurrent: true,
      inAverages: false,
      inEstimateAverages: false,
      completedCount: 1,
      completedEstimate: 3,
    }),
    period(asCalendarDate('2026-09-28'), asCalendarDate('2026-10-11')),
  ],
  ...overrides,
})

const renderView = (props: Partial<TeamCadenceMetricsReportViewProps> = {}) =>
  render(
    <TeamCadenceMetricsReportView
      metrics={createMetrics()}
      isLoading={false}
      onPeriodWindowChange={vi.fn()}
      byCount={false}
      onByCountChange={vi.fn()}
      {...props}
    />,
  )

describe('TeamCadenceMetricsReportView', () => {
  it('shows the average velocity in the team sizing method', () => {
    // Arrange & Act
    renderView()

    // Assert
    expect(screen.getByText('Average Velocity')).toBeInTheDocument()
    expect(screen.getByText('24')).toBeInTheDocument()
    expect(screen.getByText('Range 21–28')).toBeInTheDocument()
    expect(screen.getByText('Every 2 weeks')).toBeInTheDocument()
  })

  it('marks the current period as in progress', () => {
    // Arrange & Act
    renderView()

    // Assert
    const rows = screen.getAllByRole('row')
    expect(within(rows[1]).getByText('In progress')).toBeInTheDocument()
    expect(within(rows[2]).queryByText('In progress')).not.toBeInTheDocument()
  })

  it('counts work items when shown by count', () => {
    // Arrange & Act
    renderView({ byCount: true })

    // Assert
    const rows = screen.getAllByRole('row')
    expect(within(rows[2]).getByText('4')).toBeInTheDocument()
    expect(screen.queryByText('Unestimated')).not.toBeInTheDocument()
  })

  it('hides an estimate measured in another sizing method', () => {
    // Arrange
    const metrics = createMetrics({
      periods: [
        period(asCalendarDate('2026-09-28'), asCalendarDate('2026-10-11'), {
          sizingMethod: SizingMethod.Effort,
          inEstimateAverages: false,
        }),
      ],
    })

    // Act
    renderView({ metrics })

    // Assert
    expect(
      screen.getByText('1 period was measured in another sizing method'),
    ).toBeInTheDocument()
  })

  it('shows the window in use, marking none as a default', () => {
    // Arrange & Act
    renderView()

    // Assert
    expect(screen.getByText('7 periods')).toBeInTheDocument()
    expect(screen.queryByText(/\(default\)/)).not.toBeInTheDocument()
  })

  it('explains a team with no cadence', () => {
    // Arrange & Act
    renderView({
      metrics: createMetrics({
        cadenceWeeks: undefined,
        byCount: undefined,
        byEstimate: undefined,
        periods: [],
      }),
    })

    // Assert
    expect(screen.getByText(/The team has no cadence/)).toBeInTheDocument()
  })
})

describe('TeamCadenceMetricsReport', () => {
  beforeEach(() => {
    vi.mocked(useGetTeamCadenceMetricsQuery).mockReturnValue({
      data: createMetrics(),
      isFetching: false,
      error: undefined,
    } as unknown as ReturnType<typeof useGetTeamCadenceMetricsQuery>)
  })

  it("starts on the team's velocity window", () => {
    // Arrange
    showsMetricSet(reading('work.team-velocity', 9))

    // Act
    render(<TeamCadenceMetricsReport teamId="team-1" />)

    // Assert
    expect(useGetTeamCadenceMetricsQuery).toHaveBeenLastCalledWith(
      { teamId: 'team-1', periodWindow: 9 },
      { skip: false },
    )
  })

  it("keeps following the organization's window while velocity does", () => {
    // Arrange
    showsMetricSet(reading('work.team-velocity', 6, true))

    // Act
    render(<TeamCadenceMetricsReport teamId="team-1" />)

    // Assert
    expect(useGetTeamCadenceMetricsQuery).toHaveBeenLastCalledWith(
      { teamId: 'team-1', periodWindow: undefined },
      { skip: false },
    )
  })

  it("opens at a link's window over the team's", () => {
    // Arrange
    showsMetricSet(reading('work.team-velocity', 9))

    // Act
    render(<TeamCadenceMetricsReport teamId="team-1" start={4} />)

    // Assert
    expect(useGetTeamCadenceMetricsQuery).toHaveBeenLastCalledWith(
      { teamId: 'team-1', periodWindow: 4 },
      { skip: false },
    )
  })
  it("starts on the organization's window when the metric set fails to load", () => {
    // Arrange
    vi.mocked(useGetMetricSetQuery).mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: true,
    } as unknown as ReturnType<typeof useGetMetricSetQuery>)

    // Act
    render(<TeamCadenceMetricsReport teamId="team-1" />)

    // Assert
    expect(useGetTeamCadenceMetricsQuery).toHaveBeenLastCalledWith(
      { teamId: 'team-1', periodWindow: undefined },
      { skip: false },
    )
  })

  it('waits for the metric set before asking for the velocity', () => {
    // Arrange
    vi.mocked(useGetMetricSetQuery).mockReturnValue({
      data: undefined,
      isLoading: true,
    } as unknown as ReturnType<typeof useGetMetricSetQuery>)
    vi.mocked(useGetTeamCadenceMetricsQuery).mockClear()

    // Act
    render(<TeamCadenceMetricsReport teamId="team-1" />)

    // Assert
    expect(useGetTeamCadenceMetricsQuery).not.toHaveBeenCalled()
  })
})
