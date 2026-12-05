import type { ApiResponseError } from '@/src/services/api-response-error'
import { render, screen } from '@testing-library/react'
import { TeamThroughputForecastDto } from '@/src/services/api/wayd.schemas'
import { ForecastOutcome } from './forecast-formatting'
import ThroughputForecast from './throughput-forecast'
import { asCalendarDate } from '@/src/utils/calendar-date'

vi.mock('next/dynamic', () => ({
  default: () => {
    const Component = () => <div data-testid="column-chart" />
    Component.displayName = 'MockColumnChart'
    return Component
  },
}))

vi.mock('../../contexts/theme', () => ({
  default: vi.fn(() => ({
    antDesignChartsTheme: 'light',
    token: { colorPrimary: '#1677ff' },
  })),
}))

const createForecast = (
  overrides: Partial<TeamThroughputForecastDto> = {},
): TeamThroughputForecastDto =>
  ({
    outcome: { id: ForecastOutcome.Forecast, name: 'Forecast' },
    team: {
      team: { id: 't1', key: 7, name: 'Atlas', code: 'ATL', type: 'Team' },
      from: asCalendarDate('2026-06-24'),
      to: asCalendarDate('2026-09-21'),
      itemsCompleted: 45,
    },
    forecastStart: asCalendarDate('2026-09-22'),
    targetDate: asCalendarDate('2026-10-05'),
    days: 14,
    backlogWorkItems: 8,
    lookbackDays: 90,
    startedWorkFirst: true,
    trials: 100,
    percentiles: [
      {
        confidence: 85,
        workItems: 6,
        throughWorkItem: {
          id: 'w6',
          key: 'CORE-6',
          workspaceKey: 'CORE',
          title: 'Sixth',
        },
      },
      { confidence: 50, workItems: 9, throughWorkItem: undefined },
    ],
    histogram: [{ workItems: 6, trials: 100 }],
    ...overrides,
  }) as unknown as TeamThroughputForecastDto

const problem = (
  status: number,
  detail?: string,
  errors?: Record<string, string[]>,
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/forecast',
  headers: {},
  detail,
  errors,
})

describe('ThroughputForecast', () => {
  it('shows the work items finished at each confidence and how far down the backlog', () => {
    render(<ThroughputForecast forecast={createForecast()} isLoading={false} />)

    expect(screen.getByText('85% likely')).toBeInTheDocument()
    expect(screen.getByText('6 work items')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'CORE-6' })).toHaveAttribute(
      'href',
      '/work/workspaces/CORE/work-items/CORE-6',
    )
    expect(screen.getByText('the whole backlog')).toBeInTheDocument()
  })

  it('explains too little history instead of forecasting', () => {
    render(
      <ThroughputForecast
        forecast={createForecast({
          outcome: {
            id: ForecastOutcome.NotEnoughHistory,
            name: 'Not Enough History',
          },
          percentiles: [],
          histogram: [],
        })}
        isLoading={false}
      />,
    )

    expect(screen.getByText('Not Enough History')).toBeInTheDocument()
    expect(screen.queryByTestId('column-chart')).not.toBeInTheDocument()
  })
  it.each([
    [
      'a refused option shows its 422 messages',
      problem(422, 'One or more validation errors occurred.', {
        'Options.LookbackDays': [
          'The history window must be between 30 and 365 days.',
        ],
      }),
      'The history window must be between 30 and 365 days.',
    ],
    [
      'a 400 shows its detail',
      problem(400, 'The team has no completed work.'),
      'The team has no completed work.',
    ],
    [
      'a server failure shows the fallback',
      problem(500, 'NullReferenceException'),
      'Unable to load the forecast.',
    ],
  ])('%s', (_, error, expected) => {
    // Arrange / Act
    render(<ThroughputForecast isLoading={false} error={error} />)

    // Assert
    expect(screen.getByText(expected)).toBeInTheDocument()
  })
})
