import {
  KpiDetailsDto,
  KpiExpressedAs,
  KpiHealth,
  KpiMeasurementDto,
  KpiMeasurementSource,
  KpiMeasurementState,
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
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import KpiDetailsDrawer from './kpi-details-drawer'

const mockGetKpi = vi.fn()
const mockRecalculate = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

vi.mock('@/src/store/features/common/kpis-api', () => ({
  useGetKpiQuery: (...args: unknown[]) => mockGetKpi(...args),
  useCloseKpiMutation: () => [vi.fn()],
  useReopenKpiMutation: () => [vi.fn()],
  useRemoveKpiMutation: () => [vi.fn()],
  useRemoveKpiMeasurementMutation: () => [vi.fn()],
  useResetKpiMeasurementMutation: () => [vi.fn()],
  useRecalculateKpiMutation: () => [mockRecalculate, { isLoading: false }],
}))

// Confirms without the signed-in session the real hook reads.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useConfirmModal: ({ onSubmit, onComplete, onCancel }) => ({
    isOpen: true,
    isSaving: false,
    handleOk: async () => {
      if (await onSubmit()) onComplete()
    },
    handleCancel: onCancel,
  }),
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: mockError, success: mockSuccess }),
}))

vi.mock('@/src/components/common/charts', () => ({
  Line: () => <div data-testid="history-chart" />,
}))

// The actions as plain buttons, so a test reads which are offered without opening the menu.
vi.mock('@/src/components/common/page-actions', () => ({
  default: ({
    actionItems,
  }: {
    actionItems: { key?: string; label?: string; onClick?: () => void }[]
  }) => (
    <div>
      {actionItems
        .filter((item) => item.label)
        .map((item) => (
          <button key={item.key} onClick={item.onClick}>
            {item.label}
          </button>
        ))}
    </div>
  ),
}))

const subject = {
  subjectType: 'organization.team' as const,
  subjectId: 'team-1',
}

const q1 = {
  date: asCalendarDate('2026-03-31'),
  label: 'Q1',
  plannedValue: 12,
  atRiskValue: 11,
}

const q2 = {
  date: asCalendarDate('2026-06-30'),
  label: 'Q2',
  plannedValue: 15,
}

const summary = (overrides: Partial<KpiSummaryDto> = {}): KpiSummaryDto => ({
  id: 'kpi-1',
  key: 1,
  name: 'Throughput',
  source: KpiSource.Manual,
  expressedAs: KpiExpressedAs.Value,
  window: { kind: KpiWindowKind.PerPeriod },
  checkpoints: [q1, q2],
  status: KpiStatus.Active,
  order: 0,
  goal: {
    direction: KpiTargetDirection.Increase,
    baselineValue: 10,
    targetKind: KpiTargetKind.Absolute,
    targetValue: 20,
    resolvedTargetValue: 20,
  },
  reading: {
    value: 12,
    trend: KpiTrend.NoData,
    health: KpiHealth.Healthy,
    checkpoint: q1,
  },
  recentValues: [],
  ...overrides,
})

const details = (overrides: Partial<KpiDetailsDto> = {}): KpiDetailsDto => ({
  kpi: summary(),
  subjectName: 'Cards',
  canManage: true,
  measurements: [],
  checkpointReadings: [
    {
      checkpoint: q1,
      measurement: {
        periodStart: asCalendarDate('2026-03-01'),
        periodEnd: asCalendarDate('2026-03-31'),
        value: 12,
      },
      reading: { value: 12, trend: KpiTrend.NoData, health: KpiHealth.Healthy },
    },
    {
      checkpoint: q2,
      reading: { trend: KpiTrend.NoData },
    },
  ],
  ...overrides,
})

const measurement = (
  overrides: Partial<KpiMeasurementDto> = {},
): KpiMeasurementDto => ({
  id: 'm-1',
  value: 4,
  periodStart: asCalendarDate('2026-02-16'),
  periodEnd: asCalendarDate('2026-11-08'),
  measuredOn: asCalendarDate('2026-11-09'),
  source: KpiMeasurementSource.System,
  state: KpiMeasurementState.Provisional,
  possiblyStale: false,
  ...overrides,
})

const metricKpi = () =>
  summary({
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
    suffix: 'days',
  })

const renderDrawer = (data: KpiDetailsDto) => {
  mockGetKpi.mockReturnValue({
    data,
    isLoading: false,
    error: undefined,
    refetch: vi.fn(),
  })
  render(<KpiDetailsDrawer subject={subject} kpiId="kpi-1" onClose={vi.fn()} />)
}

describe('KpiDetailsDrawer', () => {
  beforeEach(() => {
    mockGetKpi.mockReset()
    mockRecalculate.mockReset()
    mockSuccess.mockReset()
    mockError.mockReset()
  })

  it('offers a retry, not an endless skeleton, when the KPI cannot be loaded', async () => {
    // Arrange
    const refetch = vi.fn()
    mockGetKpi.mockReturnValue({
      data: undefined,
      isLoading: false,
      error: { status: 404 },
      refetch,
    })
    render(
      <KpiDetailsDrawer subject={subject} kpiId="kpi-1" onClose={vi.fn()} />,
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText(
        'The KPI could not be loaded. It may have been removed.',
      ),
    ).toBeInTheDocument()
    expect(refetch).toHaveBeenCalled()
  })

  it('says which checkpoint the latest value was judged against', () => {
    // Act
    renderDrawer(details())

    // Assert
    expect(screen.getByText('Judged against')).toBeInTheDocument()
    expect(screen.getByText(/Q1 plan:/)).toBeInTheDocument()
  })

  it('offers the checkpoint plan on an open KPI the viewer manages', () => {
    // Act
    renderDrawer(details())

    // Assert
    expect(
      screen.getByRole('button', { name: 'Checkpoint Plan' }),
    ).toBeInTheDocument()
  })

  it('does not offer the checkpoint plan on a closed KPI', () => {
    // Act
    renderDrawer(details({ kpi: summary({ status: KpiStatus.Closed }) }))

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Checkpoint Plan' }),
    ).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Reopen' })).toBeInTheDocument()
  })

  it('offers no actions to a viewer who cannot manage the KPI', () => {
    // Act
    renderDrawer(details({ canManage: false }))

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Checkpoint Plan' }),
    ).not.toBeInTheDocument()
  })

  it('lists each checkpoint, marking one nothing was read against', () => {
    // Act
    renderDrawer(details())

    // Assert
    expect(screen.getByText('Q2')).toBeInTheDocument()
    expect(screen.getByText('Not measured')).toBeInTheDocument()
  })

  it('names the metric and schedule a computed KPI is taken on', () => {
    // Act
    renderDrawer(details({ kpi: metricKpi() }))

    // Assert
    expect(screen.getByText('Team cycle time')).toBeInTheDocument()
    expect(screen.getByText(/Weekly, as of Sunday/)).toBeInTheDocument()
  })

  it('says a KPI with no metric is entered by hand', () => {
    // Act
    renderDrawer(details())

    // Assert
    expect(screen.getByText('Entered by hand')).toBeInTheDocument()
  })

  it('tags each measurement with how its value came about', () => {
    // Act
    renderDrawer(
      details({
        kpi: metricKpi(),
        measurements: [
          measurement({ id: 'm-1' }),
          measurement({ id: 'm-2', state: KpiMeasurementState.Final }),
          measurement({
            id: 'm-3',
            source: KpiMeasurementSource.Corrected,
            state: KpiMeasurementState.Final,
          }),
          measurement({
            id: 'm-4',
            source: KpiMeasurementSource.Manual,
            state: undefined,
          }),
        ],
      }),
    )

    // Assert
    expect(screen.getByText('Provisional')).toBeInTheDocument()
    expect(screen.getByText('Final')).toBeInTheDocument()
    expect(screen.getByText('Corrected')).toBeInTheDocument()
    expect(screen.getByText('Manual')).toBeInTheDocument()
  })

  it('shows the computed value beneath a corrected one', () => {
    // Act
    renderDrawer(
      details({
        kpi: metricKpi(),
        measurements: [
          measurement({
            value: 3,
            computedValue: 3.8,
            source: KpiMeasurementSource.Corrected,
          }),
        ],
      }),
    )

    // Assert
    expect(screen.getByText('3 days')).toBeInTheDocument()
    expect(screen.getByText('computed 3.8 days')).toBeInTheDocument()
  })

  it('marks a computed value whose data changed after it was computed', () => {
    // Act
    renderDrawer(
      details({
        kpi: metricKpi(),
        measurements: [
          measurement({ id: 'm-1', possiblyStale: true }),
          measurement({ id: 'm-2', periodEnd: asCalendarDate('2026-11-01') }),
        ],
      }),
    )

    // Assert
    expect(screen.getAllByLabelText(/^Possibly stale/)).toHaveLength(1)
  })

  it('offers recalculating and backfilling an open computed KPI', () => {
    // Act
    renderDrawer(details({ kpi: metricKpi() }))

    // Assert
    expect(
      screen.getByRole('button', { name: 'Recalculate All' }),
    ).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Backfill History' }),
    ).toBeInTheDocument()
  })

  it('offers changing the source of an open KPI', () => {
    // Act
    renderDrawer(details())

    // Assert
    expect(
      screen.getByRole('button', { name: 'Change Source' }),
    ).toBeInTheDocument()
  })

  it('offers neither on a KPI entered by hand', () => {
    // Act
    renderDrawer(details())

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Recalculate All' }),
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Backfill History' }),
    ).not.toBeInTheDocument()
  })

  it('says so when a recalculation changed only provisional values', async () => {
    // Arrange
    mockRecalculate.mockReturnValue({
      unwrap: () =>
        Promise.resolve({
          applied: true,
          requiresConfirmation: false,
          skippedCorrected: 0,
          changes: [
            {
              measurementId: 'm-1',
              periodStart: asCalendarDate('2026-02-16'),
              periodEnd: asCalendarDate('2026-11-08'),
              state: KpiMeasurementState.Provisional,
              previousValue: 4,
              newValue: 4.5,
            },
          ],
        }),
    })
    renderDrawer(details({ kpi: metricKpi() }))

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Recalculate All' }),
    )

    // Assert
    expect(mockRecalculate).toHaveBeenCalledWith({
      ...subject,
      kpiId: 'kpi-1',
      measurementId: undefined,
      confirm: false,
    })
    expect(mockSuccess).toHaveBeenCalledWith('Recalculated. 1 value changed.')
    expect(
      screen.queryByText('Replace settled values?'),
    ).not.toBeInTheDocument()
  })

  it.each([
    ...failedSubmits('The values could not be recalculated.'),
    [
      'a 422 shows the fallback',
      refused({ status: 422, errors: { Confirm: ['Invalid.'] } }),
      'The values could not be recalculated.',
    ],
  ])('reports a failed recalculation: %s', async (_, error, shown) => {
    // Arrange
    mockRecalculate.mockReturnValue({ unwrap: () => Promise.reject(error) })
    renderDrawer(details({ kpi: metricKpi() }))

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Recalculate All' }),
    )

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it('lists old and new values, and replaces settled ones only once confirmed', async () => {
    // Arrange
    const waiting = {
      applied: false,
      requiresConfirmation: true,
      skippedCorrected: 1,
      changes: [
        {
          measurementId: 'm-1',
          periodStart: asCalendarDate('2026-02-16'),
          periodEnd: asCalendarDate('2026-11-01'),
          state: KpiMeasurementState.Final,
          previousValue: 3.6,
          newValue: 3.9,
        },
        {
          measurementId: 'm-2',
          periodStart: asCalendarDate('2026-02-16'),
          periodEnd: asCalendarDate('2026-10-25'),
          state: KpiMeasurementState.Final,
          previousValue: 4.1,
        },
        {
          measurementId: 'm-3',
          periodStart: asCalendarDate('2026-02-16'),
          periodEnd: asCalendarDate('2026-10-18'),
          state: KpiMeasurementState.Final,
          previousValue: 5,
          newValue: 5,
        },
      ],
    }
    mockRecalculate
      .mockReturnValueOnce({ unwrap: () => Promise.resolve(waiting) })
      .mockReturnValueOnce({
        unwrap: () => Promise.resolve({ ...waiting, applied: true }),
      })
    renderDrawer(details({ kpi: metricKpi() }))
    await userEvent.click(
      screen.getByRole('button', { name: 'Recalculate All' }),
    )

    // Act
    expect(screen.getByText('Replace settled values?')).toBeInTheDocument()
    expect(screen.getByText('3.6 days')).toBeInTheDocument()
    expect(screen.getByText('3.9 days')).toBeInTheDocument()
    expect(screen.getByText('Removed (no value)')).toBeInTheDocument()
    expect(screen.queryByText('5 days')).not.toBeInTheDocument()
    expect(
      screen.getByText(/1 corrected value is left alone/),
    ).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Replace' }))

    // Assert
    expect(mockRecalculate).toHaveBeenLastCalledWith({
      ...subject,
      kpiId: 'kpi-1',
      measurementId: undefined,
      confirm: true,
    })
  })

  it('offers correcting and recalculating a computed value, never a hand edit', async () => {
    // Arrange
    renderDrawer(details({ kpi: metricKpi(), measurements: [measurement()] }))

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Measurement actions' }))
    await act(async () => {})

    // Assert
    expect(
      screen.getAllByRole('menuitem').map((item) => item.textContent?.trim()),
    ).toEqual(['Correct', 'Recalculate', 'Remove'])
  })

  it('offers changing and resetting a corrected value', async () => {
    // Arrange
    renderDrawer(
      details({
        kpi: metricKpi(),
        measurements: [
          measurement({
            source: KpiMeasurementSource.Corrected,
            computedValue: 3.8,
          }),
        ],
      }),
    )

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Measurement actions' }))
    await act(async () => {})

    // Assert
    expect(
      screen.getAllByRole('menuitem').map((item) => item.textContent?.trim()),
    ).toEqual(['Change Correction', 'Reset to Computed', 'Remove'])
  })

  it('offers none of the computing actions on a closed KPI', () => {
    // Act
    renderDrawer(
      details({
        kpi: { ...metricKpi(), status: KpiStatus.Closed },
        measurements: [measurement()],
      }),
    )

    // Assert
    for (const label of [
      'Recalculate All',
      'Backfill History',
      'Change Source',
    ])
      expect(
        screen.queryByRole('button', { name: label }),
      ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Measurement actions' }),
    ).not.toBeInTheDocument()
  })

  it('lets a keyboard reach why a value may be stale', () => {
    // Act
    renderDrawer(
      details({
        kpi: metricKpi(),
        measurements: [measurement({ possiblyStale: true })],
      }),
    )

    // Assert
    const icon = screen.getByLabelText(/^Possibly stale: Its data changed/)
    expect(icon).toHaveAttribute('tabindex', '0')
  })
})
