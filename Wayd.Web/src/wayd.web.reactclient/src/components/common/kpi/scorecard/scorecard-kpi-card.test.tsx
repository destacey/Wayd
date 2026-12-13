import {
  KpiExpressedAs,
  KpiHealth,
  KpiSnapshotFrequency,
  KpiSource,
  KpiStatus,
  KpiSummaryDto,
  KpiTargetDirection,
  KpiTargetKind,
  KpiTrend,
  KpiWindowKind,
} from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { render, screen } from '@testing-library/react'
import ScorecardKpiCard from './scorecard-kpi-card'

vi.mock('@/src/components/common/charts', () => ({
  Line: ({ data }: { data: { value: number }[] }) => (
    <div data-testid="sparkline">{data.map((d) => d.value).join(', ')}</div>
  ),
}))

const point = (day: string, value: number) => ({
  periodStart: asCalendarDate(day),
  periodEnd: asCalendarDate(day),
  value,
})

const q1 = {
  date: asCalendarDate('2026-03-31'),
  label: 'Q1',
  plannedValue: 12,
}

const kpi = (overrides: Partial<KpiSummaryDto> = {}): KpiSummaryDto => ({
  id: 'kpi-1',
  key: 1,
  name: 'Throughput',
  suffix: 'items',
  source: KpiSource.Manual,
  expressedAs: KpiExpressedAs.Value,
  window: { kind: KpiWindowKind.PerPeriod },
  checkpoints: [q1],
  status: KpiStatus.Active,
  order: 0,
  goal: {
    direction: KpiTargetDirection.Increase,
    baselineValue: 10,
    targetKind: KpiTargetKind.Absolute,
    targetValue: 20,
    resolvedTargetValue: 20,
  },
  reading: { value: 12, trend: KpiTrend.NoData, health: KpiHealth.Healthy },
  recentValues: [],
  ...overrides,
})

describe('ScorecardKpiCard', () => {
  it('shows the checkpoint the latest value was judged against', () => {
    // Arrange
    const judged = kpi({
      reading: {
        value: 12,
        trend: KpiTrend.NoData,
        health: KpiHealth.Healthy,
        checkpoint: q1,
      },
    })

    // Act
    render(<ScorecardKpiCard kpi={judged} onOpen={vi.fn()} />)

    // Assert
    expect(screen.getByText(/^Q1 plan/)).toBeInTheDocument()
  })

  it('shows no checkpoint when the latest value was judged against the target', () => {
    // Act
    render(<ScorecardKpiCard kpi={kpi()} onOpen={vi.fn()} />)

    // Assert
    expect(screen.queryByText(/plan/)).not.toBeInTheDocument()
    expect(screen.getByText(/^Target/)).toBeInTheDocument()
  })

  it('says a metric-sourced KPI is computed, and how often', () => {
    // Arrange
    const computed = kpi({
      source: KpiSource.Metric,
      metric: {
        metricCode: 'work.team-cycle-time',
        metricName: 'Team cycle time',
        frequency: KpiSnapshotFrequency.Weekly,
      },
      window: {
        kind: KpiWindowKind.Cumulative,
        anchorDate: asCalendarDate('2026-02-16'),
      },
    })

    // Act
    render(<ScorecardKpiCard kpi={computed} onOpen={vi.fn()} />)

    // Assert
    expect(screen.getByText(/computed weekly$/)).toBeInTheDocument()
  })

  it('says nothing of computing for a KPI entered by hand', () => {
    // Act
    render(<ScorecardKpiCard kpi={kpi()} onOpen={vi.fn()} />)

    // Assert
    expect(screen.queryByText(/computed/)).not.toBeInTheDocument()
  })

  it('draws every value it is given, and nothing but the measurements', () => {
    // Arrange
    const recent = kpi({
      checkpoints: [],
      recentValues: [point('2026-03-02', 13), point('2026-03-09', 14)],
    })
    const history = [
      point('2026-02-23', 12),
      point('2026-03-02', 13),
      point('2026-03-09', 14),
    ]

    // Act
    render(<ScorecardKpiCard kpi={recent} history={history} onOpen={vi.fn()} />)

    // Assert
    expect(screen.getByTestId('sparkline')).toHaveTextContent(/^12, 13, 14$/)
  })

  it('draws the recent values until the full history arrives', () => {
    // Arrange
    const recent = kpi({
      checkpoints: [],
      recentValues: [point('2026-03-02', 13), point('2026-03-09', 14)],
    })

    // Act
    render(<ScorecardKpiCard kpi={recent} onOpen={vi.fn()} />)

    // Assert
    expect(screen.getByTestId('sparkline')).toHaveTextContent(/^13, 14$/)
  })
})
