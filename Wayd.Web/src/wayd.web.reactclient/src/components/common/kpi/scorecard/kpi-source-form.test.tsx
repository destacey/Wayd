import {
  IsoDayOfWeek,
  KpiExpressedAs,
  KpiMetricDto,
  KpiMetricKind,
  KpiOutlierMethod,
  KpiRollingUnit,
  KpiSampleStatistic,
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
import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import KpiSourceForm from './kpi-source-form'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'

const mockSuccess = vi.fn()
const mockError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: mockError, success: mockSuccess }),
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const metric = (overrides: Partial<KpiMetricDto> = {}): KpiMetricDto => ({
  code: 'work.team-cycle-time',
  name: 'Team cycle time',
  description: 'Median days from activated to done.',
  unit: 'days',
  direction: KpiTargetDirection.Decrease,
  kind: KpiMetricKind.Duration,
  supportedWindows: [KpiWindowKind.Cumulative, KpiWindowKind.Rolling],
  defaultWindow: {
    kind: KpiWindowKind.Rolling,
    rollingCount: 90,
    rollingUnit: KpiRollingUnit.Days,
  },
  ...overrides,
})

const mockChangeSource = vi.fn()
const mockRefetchMetrics = vi.fn()
const mockMetricsQuery = vi.fn()
vi.mock('@/src/store/features/common/kpis-api', () => ({
  useChangeKpiSourceMutation: () => [mockChangeSource],
  useGetKpiMetricsQuery: () => mockMetricsQuery(),
}))

const metricsLoaded = () => ({
  data: [
    metric(),
    metric({
      code: 'work.team-velocity',
      name: 'Team velocity',
      supportedWindows: [KpiWindowKind.PerPeriod],
    }),
  ],
  isLoading: false,
  isError: false,
  refetch: mockRefetchMetrics,
})

const subject = {
  subjectType: 'organization.team' as const,
  subjectId: 'team-1',
}

const kpi = (overrides: Partial<KpiSummaryDto> = {}): KpiSummaryDto => ({
  id: 'kpi-1',
  key: 7,
  name: 'Cycle time',
  suffix: 'days',
  source: KpiSource.Manual,
  expressedAs: KpiExpressedAs.Value,
  window: {
    kind: KpiWindowKind.Cumulative,
    anchorDate: asCalendarDate('2026-02-16'),
  },
  checkpoints: [],
  status: KpiStatus.Active,
  order: 0,
  goal: {
    direction: KpiTargetDirection.Decrease,
    targetKind: KpiTargetKind.Absolute,
    targetValue: 5,
    resolvedTargetValue: 5,
  },
  reading: { trend: KpiTrend.NoData },
  recentValues: [],
  ...overrides,
})

const computedKpi = () =>
  kpi({
    source: KpiSource.Metric,
    metric: {
      metricCode: 'work.team-cycle-time',
      metricName: 'Team cycle time',
      frequency: KpiSnapshotFrequency.Weekly,
      weekday: IsoDayOfWeek.Friday,
    },
  })

const averageOfAll = {
  statistic: KpiSampleStatistic.Average,
  percentile: 100,
  outlierMethod: KpiOutlierMethod.Balanced,
}

/** Two metrics over a sample of items, both measured over the KPI's window. */
const sampledMetricsLoaded = () => ({
  ...metricsLoaded(),
  data: [
    metric({ defaultSampling: averageOfAll }),
    metric({
      code: 'work.team-lead-time',
      name: 'Team lead time',
      defaultSampling: averageOfAll,
    }),
  ],
})

/** A cycle time KPI on the median of the fastest 80% of its items. */
const sampledKpi = () =>
  kpi({
    source: KpiSource.Metric,
    metric: {
      metricCode: 'work.team-cycle-time',
      metricName: 'Team cycle time',
      frequency: KpiSnapshotFrequency.Weekly,
      weekday: IsoDayOfWeek.Friday,
      sampling: {
        statistic: KpiSampleStatistic.Median,
        percentile: 80,
        outlierMethod: KpiOutlierMethod.Forecasting,
      },
    },
  })

const renderForm = async (editing: KpiSummaryDto) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <KpiSourceForm
        subject={subject}
        kpi={editing}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
  })
  return { onFormComplete }
}

const openMetrics = async () => {
  const input = screen.getByRole('combobox', { name: /Metric/ })
  await userEvent.click(input)
  const listboxId = input.getAttribute('aria-controls')!
  return await waitFor(() => {
    const el = document
      .getElementById(listboxId)
      ?.closest('.ant-select-dropdown') as HTMLElement | null
    if (!el) throw new Error('no dropdown')
    return el
  })
}

describe('KpiSourceForm', () => {
  beforeEach(() => {
    mockError.mockReset()
    mockChangeSource.mockReset()
    mockSuccess.mockReset()
    mockMetricsQuery.mockReset()
    mockMetricsQuery.mockImplementation(metricsLoaded)
    mockChangeSource.mockReturnValue({
      unwrap: () =>
        Promise.resolve({ recorded: 0, noValue: 0, settled: 0, removed: 0 }),
    })
  })

  it("offers only the metrics measured over the KPI's window", async () => {
    // Arrange
    await renderForm(kpi())
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )

    // Act
    const metrics = await openMetrics()

    // Assert
    expect(within(metrics).getByTitle('Team cycle time')).toBeInTheDocument()
    expect(
      within(metrics).queryByTitle('Team velocity'),
    ).not.toBeInTheDocument()
  })

  it('switches a KPI entered by hand to a metric, computing its history', async () => {
    // Arrange
    mockChangeSource.mockReturnValue({
      unwrap: () =>
        Promise.resolve({ recorded: 40, noValue: 1, settled: 0, removed: 0 }),
    })
    const { onFormComplete } = await renderForm(kpi())
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )
    const metrics = await openMetrics()
    await userEvent.click(within(metrics).getByTitle('Team cycle time'))
    fireEvent.click(screen.getByRole('radio', { name: /Monthly/ }))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockChangeSource).toHaveBeenCalledWith({
      ...subject,
      kpiId: 'kpi-1',
      request: {
        metric: {
          metricCode: 'work.team-cycle-time',
          frequency: KpiSnapshotFrequency.Monthly,
          weekday: undefined,
        },
        backfillFrom: undefined,
      },
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Source changed. 40 values computed; 1 day had no value.',
    )
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('starts from the current metric and schedule', async () => {
    // Act
    await renderForm(computedKpi())

    // Assert
    expect(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    ).toBeChecked()
    expect(screen.getByTitle('Team cycle time')).toBeInTheDocument()
    expect(screen.getByTitle('Friday')).toBeInTheDocument()
  })

  it('returns a computed KPI to hand entry, keeping its history', async () => {
    // Arrange
    await renderForm(computedKpi())
    fireEvent.click(screen.getByRole('radio', { name: 'Entered by hand' }))

    // Act
    expect(
      screen.getByText(/What it computed stays as history/),
    ).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockChangeSource).toHaveBeenCalledWith({
      ...subject,
      kpiId: 'kpi-1',
      request: {},
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'The KPI is entered by hand again.',
    )
  })

  it.each(
    failedSubmits(
      "An error occurred while changing the KPI's source. Please try again.",
    ),
  )(
    'stays open when changing the source fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockChangeSource.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const { onFormComplete } = await renderForm(computedKpi())
      fireEvent.click(screen.getByRole('radio', { name: 'Entered by hand' }))

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Save' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it('keeps Save disabled until the source differs from the KPI', async () => {
    // Arrange
    await renderForm(computedKpi())
    const save = screen.getByRole('button', { name: 'Save' })
    expect(save).toBeDisabled()

    // Act
    fireEvent.click(screen.getByRole('radio', { name: /Monthly/ }))

    // Assert
    expect(save).toBeEnabled()
  })

  it("starts from the KPI's sampling", async () => {
    // Arrange
    mockMetricsQuery.mockImplementation(sampledMetricsLoaded)

    // Act
    await renderForm(sampledKpi())

    // Assert
    expect(screen.getByTitle('Median')).toBeInTheDocument()
    expect(screen.getByRole('spinbutton', { name: /Percentile/ })).toHaveValue(
      '80',
    )
    expect(screen.getByTitle('Forecasting')).toBeInTheDocument()
  })

  it("restores the KPI's sampling when its metric is chosen again", async () => {
    // Arrange
    mockMetricsQuery.mockImplementation(sampledMetricsLoaded)
    await renderForm(sampledKpi())
    await userEvent.click(
      within(await openMetrics()).getByTitle('Team lead time'),
    )
    expect(screen.getByTitle('Average')).toBeInTheDocument()

    // Act
    await userEvent.click(
      within(await openMetrics()).getByTitle('Team cycle time'),
    )

    // Assert
    expect(screen.getByTitle('Median')).toBeInTheDocument()
    expect(screen.getByRole('spinbutton', { name: /Percentile/ })).toHaveValue(
      '80',
    )
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('sends the history start the person chose', async () => {
    // Arrange
    await renderForm(kpi())
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )
    const metrics = await openMetrics()
    await userEvent.click(within(metrics).getByTitle('Team cycle time'))
    const from = screen.getByRole('textbox', { name: /Compute history from/ })
    await userEvent.click(from)
    await userEvent.type(from, 'Mar 1, 2026{enter}')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockChangeSource).toHaveBeenCalledWith({
      ...subject,
      kpiId: 'kpi-1',
      request: {
        metric: {
          metricCode: 'work.team-cycle-time',
          frequency: KpiSnapshotFrequency.Weekly,
          weekday: IsoDayOfWeek.Sunday,
        },
        backfillFrom: '2026-03-01',
      },
    })
  })

  it('says when the metrics could not be loaded, rather than advising a new KPI', async () => {
    // Arrange
    mockMetricsQuery.mockImplementation(() => ({
      ...metricsLoaded(),
      data: undefined,
      isError: true,
    }))
    await renderForm(kpi())

    // Act
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )

    // Assert
    expect(
      screen.getByText('The metrics could not be loaded.'),
    ).toBeInTheDocument()
    expect(
      screen.queryByText(/Close it and add a new KPI/),
    ).not.toBeInTheDocument()
  })

  it('offers no metric to a KPI entered by hand when none measures its kind of record', async () => {
    // Arrange
    mockMetricsQuery.mockImplementation(() => ({
      ...metricsLoaded(),
      data: [],
    }))

    // Act
    await renderForm(kpi())

    // Assert
    expect(
      screen.queryByRole('radio', { name: 'Computed by Wayd from a metric' }),
    ).not.toBeInTheDocument()
    expect(
      screen.getByText('No metric measures this kind of record yet.'),
    ).toBeInTheDocument()
  })
})
