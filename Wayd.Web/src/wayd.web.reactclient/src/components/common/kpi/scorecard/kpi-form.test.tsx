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
import type { ReactElement } from 'react'
import KpiForm from './kpi-form'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'

const mockError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: mockError, success: vi.fn() }),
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

const mockAdd = vi.fn()
const mockUpdate = vi.fn()
vi.mock('@/src/store/features/common/kpis-api', () => ({
  useAddKpiMutation: () => [mockAdd],
  useUpdateKpiMutation: () => [mockUpdate],
  useGetKpiCategoriesQuery: () => ({ data: [] }),
  useGetKpiMetricsQuery: () => mockMetricsQuery(),
}))

const mockRefetchMetrics = vi.fn()
const mockMetricsQuery = vi.fn()
const metricsLoaded = () => ({
  data: [cycleTime],
  isLoading: false,
  isError: false,
  refetch: mockRefetchMetrics,
})

const cycleTime: KpiMetricDto = {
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
}

/** Opens the Select labelled `label` and returns its dropdown. */
const openSelect = async (label: RegExp) => {
  const input = screen.getByRole('combobox', { name: label })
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

const subject = {
  subjectType: 'organization.team' as const,
  subjectId: 'team-1',
}

const kpi: KpiSummaryDto = {
  id: 'kpi-1',
  key: 7,
  name: 'Throughput',
  suffix: 'items',
  source: KpiSource.Manual,
  expressedAs: KpiExpressedAs.Value,
  window: { kind: KpiWindowKind.PerPeriod },
  checkpoints: [],
  status: KpiStatus.Active,
  order: 0,
  goal: {
    direction: KpiTargetDirection.Increase,
    baselineValue: 10,
    targetKind: KpiTargetKind.Absolute,
    targetValue: 20,
    resolvedTargetValue: 20,
  },
  reading: { trend: KpiTrend.NoData },
  recentValues: [],
}

const renderForm = async (editing?: KpiSummaryDto) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <KpiForm
        subject={subject}
        kpi={editing}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
  })
  return { onFormComplete }
}

describe('KpiForm', () => {
  beforeEach(() => {
    mockError.mockReset()
    mockAdd.mockReset()
    mockUpdate.mockReset()
    mockMetricsQuery.mockReset()
    mockMetricsQuery.mockImplementation(metricsLoaded)
    mockAdd.mockReturnValue({ unwrap: () => Promise.resolve({ id: 'new' }) })
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('saves an edit in one request carrying the details, baseline and target', async () => {
    // Arrange
    const { onFormComplete } = await renderForm(kpi)
    const name = screen.getByRole('textbox', { name: /Name/ })
    await userEvent.clear(name)
    await userEvent.type(name, 'Items delivered')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockAdd).not.toHaveBeenCalled()
    expect(mockUpdate).toHaveBeenCalledTimes(1)
    expect(mockUpdate).toHaveBeenCalledWith({
      ...subject,
      kpiId: 'kpi-1',
      request: {
        name: 'Items delivered',
        description: undefined,
        categoryId: undefined,
        prefix: undefined,
        suffix: 'items',
        expressedAs: KpiExpressedAs.Value,
        baseline: { value: 10, windowStart: undefined, windowEnd: undefined },
        target: {
          direction: KpiTargetDirection.Increase,
          kind: KpiTargetKind.Absolute,
          value: 20,
          atRiskKind: undefined,
          atRiskValue: undefined,
        },
        window: { kind: KpiWindowKind.PerPeriod },
        rollingAverageOf: undefined,
      },
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('locks the window of a KPI that has measurements', async () => {
    // Arrange & Act
    await renderForm({
      ...kpi,
      recentValues: [
        {
          periodStart: asCalendarDate('2026-10-01'),
          periodEnd: asCalendarDate('2026-10-31'),
          value: 12,
        },
      ],
    })

    // Assert
    expect(
      screen.getByText(/Fixed now that the KPI has measurements/),
    ).toBeInTheDocument()
  })

  it('adds a KPI with no baseline and no at-risk threshold', async () => {
    // Arrange
    await renderForm()
    await userEvent.type(
      screen.getByRole('textbox', { name: /Name/ }),
      'Escaped defects',
    )
    await userEvent.type(
      screen.getByRole('spinbutton', { name: /Target value/ }),
      '3',
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockAdd).toHaveBeenCalledTimes(1)
    const { request } = mockAdd.mock.calls[0][0]
    expect(request.name).toBe('Escaped defects')
    expect(request.baseline.value).toBeUndefined()
    expect(request.target).toEqual({
      direction: KpiTargetDirection.Increase,
      kind: KpiTargetKind.Absolute,
      value: 3,
      atRiskKind: undefined,
      atRiskValue: undefined,
    })
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the KPI. Please try again.',
    ),
  )('stays open when saving the KPI fails: %s', async (_, error, shown) => {
    // Arrange
    mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm(kpi)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('marks the fields a 422 names and keeps the form open', async () => {
    // Arrange
    mockUpdate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['A KPI name can be at most 128 characters.'] },
          }),
        ),
    })
    const { onFormComplete } = await renderForm(kpi)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(
      await screen.findByText('A KPI name can be at most 128 characters.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
  })

  it('adds a KPI computed from a metric, offering its unit, direction and window', async () => {
    // Arrange
    await renderForm()
    await userEvent.type(
      screen.getByRole('textbox', { name: /Name/ }),
      'Cycle time',
    )
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )
    const metrics = await openSelect(/Metric/)
    await userEvent.click(within(metrics).getByTitle('Team cycle time'))
    await userEvent.type(
      screen.getByRole('spinbutton', { name: /Target value/ }),
      '5',
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockAdd).toHaveBeenCalledTimes(1)
    const { request } = mockAdd.mock.calls[0][0]
    expect(request.suffix).toBe('days')
    expect(request.target.direction).toBe(KpiTargetDirection.Decrease)
    expect(request.window).toEqual({
      kind: KpiWindowKind.Rolling,
      anchorDate: undefined,
      rollingCount: 90,
      rollingUnit: KpiRollingUnit.Days,
    })
    expect(request.metric).toEqual({
      metricCode: 'work.team-cycle-time',
      frequency: KpiSnapshotFrequency.Weekly,
      weekday: IsoDayOfWeek.Sunday,
    })
    expect(request.backfillFrom).toBeUndefined()
  })

  it('offers only the windows a metric can be measured over', async () => {
    // Arrange
    await renderForm()
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )

    // Act
    const windows = await openSelect(/Each value covers/)

    // Assert
    expect(within(windows).queryAllByText(/^Per period/)).toHaveLength(0)
    expect(within(windows).getAllByText(/^Cumulative/).length).toBeGreaterThan(
      0,
    )
    expect(within(windows).getAllByText(/^Rolling/).length).toBeGreaterThan(0)
  })

  it('sends no metric for a KPI entered by hand', async () => {
    // Arrange
    await renderForm()
    await userEvent.type(screen.getByRole('textbox', { name: /Name/ }), 'NPS')
    await userEvent.type(
      screen.getByRole('spinbutton', { name: /Target value/ }),
      '40',
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    const { request } = mockAdd.mock.calls[0][0]
    expect(request.metric).toBeUndefined()
    expect(request.backfillFrom).toBeUndefined()
  })

  it("shows an existing KPI's source without letting the edit change it", async () => {
    // Act
    await renderForm({
      ...kpi,
      source: KpiSource.Metric,
      metric: {
        metricCode: 'work.team-cycle-time',
        metricName: 'Team cycle time',
        frequency: KpiSnapshotFrequency.Monthly,
      },
    })

    // Assert
    expect(
      screen.getByText(
        'Computed from Team cycle time (Monthly, as of the last day)',
      ),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('radio', { name: 'Computed by Wayd from a metric' }),
    ).not.toBeInTheDocument()
  })

  it('keeps a suffix and direction the person already chose when a metric is picked', async () => {
    // Arrange
    await renderForm()
    await userEvent.type(screen.getByRole('textbox', { name: /Name/ }), 'Lead')
    await userEvent.type(screen.getByRole('textbox', { name: /Suffix/ }), 'hrs')
    fireEvent.click(screen.getByRole('radio', { name: 'Lower is better' }))
    fireEvent.click(screen.getByRole('radio', { name: 'Higher is better' }))
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )
    const metrics = await openSelect(/Metric/)
    await userEvent.click(within(metrics).getByTitle('Team cycle time'))
    await userEvent.type(
      screen.getByRole('spinbutton', { name: /Target value/ }),
      '5',
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    const { request } = mockAdd.mock.calls[0][0]
    expect(request.suffix).toBe('hrs')
    expect(request.target.direction).toBe(KpiTargetDirection.Increase)
  })

  it('sends the weekday and history start the person chose', async () => {
    // Arrange
    await renderForm()
    await userEvent.type(
      screen.getByRole('textbox', { name: /Name/ }),
      'Cycle time',
    )
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )
    const metrics = await openSelect(/Metric/)
    await userEvent.click(within(metrics).getByTitle('Team cycle time'))
    const weekdays = await openSelect(/Through the end of/)
    await userEvent.click(within(weekdays).getByTitle('Wednesday'))
    const from = screen.getByRole('textbox', { name: /Compute history from/ })
    await userEvent.click(from)
    await userEvent.type(from, 'Mar 1, 2026{enter}')
    await userEvent.type(
      screen.getByRole('spinbutton', { name: /Target value/ }),
      '5',
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    const { request } = mockAdd.mock.calls[0][0]
    expect(request.metric).toEqual({
      metricCode: 'work.team-cycle-time',
      frequency: KpiSnapshotFrequency.Weekly,
      weekday: IsoDayOfWeek.Wednesday,
    })
    expect(request.backfillFrom).toBe('2026-03-01')
  })

  it("offers a sampled metric's sampling, starting from its default", async () => {
    // Arrange
    mockMetricsQuery.mockImplementation(() => ({
      ...metricsLoaded(),
      data: [
        {
          ...cycleTime,
          defaultSampling: {
            statistic: KpiSampleStatistic.Average,
            percentile: 100,
            outlierMethod: KpiOutlierMethod.Balanced,
          },
        },
      ],
    }))
    await renderForm()
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )

    // Act
    const metrics = await openSelect(/Metric/)
    await userEvent.click(within(metrics).getByTitle('Team cycle time'))

    // Assert
    expect(screen.getByTitle('Average')).toBeInTheDocument()
    expect(screen.getByRole('spinbutton', { name: /Percentile/ })).toHaveValue(
      '100',
    )
    // Every item is kept, so there is nothing to trim.
    expect(screen.getByRole('combobox', { name: /Outliers/ })).toBeDisabled()
  })

  it('offers no sampling for a metric that takes none', async () => {
    // Arrange
    await renderForm()
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )

    // Act
    const metrics = await openSelect(/Metric/)
    await userEvent.click(within(metrics).getByTitle('Team cycle time'))

    // Assert
    expect(
      screen.queryByRole('combobox', { name: /Statistic/ }),
    ).not.toBeInTheDocument()
  })

  it("marks the metric field when the server refuses the KPI's metric", async () => {
    // Arrange
    mockAdd.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: {
              'Metric.MetricCode': ['That metric does not measure teams.'],
            },
          }),
        ),
    })
    await renderForm()
    await userEvent.type(
      screen.getByRole('textbox', { name: /Name/ }),
      'Cycle time',
    )
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )
    const metrics = await openSelect(/Metric/)
    await userEvent.click(within(metrics).getByTitle('Team cycle time'))
    await userEvent.type(
      screen.getByRole('spinbutton', { name: /Target value/ }),
      '5',
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(
      await screen.findByText('That metric does not measure teams.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
  })

  it('offers no metric when none measures this kind of record', async () => {
    // Arrange
    mockMetricsQuery.mockImplementation(() => ({
      ...metricsLoaded(),
      data: [],
    }))

    // Act
    await renderForm()

    // Assert
    expect(
      screen.queryByRole('radio', { name: 'Computed by Wayd from a metric' }),
    ).not.toBeInTheDocument()
    expect(
      screen.getByText(/No metric measures this kind of record yet/),
    ).toBeInTheDocument()
  })

  it('says when the metrics could not be loaded, rather than that none exist', async () => {
    // Arrange
    mockMetricsQuery.mockImplementation(() => ({
      ...metricsLoaded(),
      data: undefined,
      isError: true,
    }))
    await renderForm()
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('The metrics could not be loaded.'),
    ).toBeInTheDocument()
    expect(mockRefetchMetrics).toHaveBeenCalled()
  })

  it('lists the metrics that arrive after the form opens', async () => {
    // Arrange
    mockMetricsQuery.mockImplementation(() => ({
      ...metricsLoaded(),
      data: undefined,
      isLoading: true,
    }))
    const props = {
      subject,
      onFormComplete: vi.fn(),
      onFormCancel: vi.fn(),
    }
    let rerender: (ui: ReactElement) => void = () => {}
    await act(async () => {
      ;({ rerender } = render(<KpiForm {...props} />))
    })
    fireEvent.click(
      screen.getByRole('radio', { name: 'Computed by Wayd from a metric' }),
    )

    // Act
    mockMetricsQuery.mockImplementation(metricsLoaded)
    await act(async () => rerender(<KpiForm {...props} />))
    const metrics = await openSelect(/Metric/)

    // Assert
    expect(within(metrics).getByTitle('Team cycle time')).toBeInTheDocument()
  })
})
