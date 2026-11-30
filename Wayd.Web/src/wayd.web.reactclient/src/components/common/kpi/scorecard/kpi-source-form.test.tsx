import type { UseModalFormOptions } from '@/src/hooks'
import {
  IsoDayOfWeek,
  KpiExpressedAs,
  KpiMetricDto,
  KpiMetricKind,
  KpiRollingUnit,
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

const mockSuccess = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: vi.fn(), success: mockSuccess }),
}))

// Submit through validateFields, as the real hook does, with a real form instance.
vi.mock(import('@/src/hooks'), async () => {
  const { Form } = await vi.importActual<typeof import('antd')>('antd')
  return {
    useModalForm: <TValues,>({
      onSubmit,
      onComplete,
    }: UseModalFormOptions<TValues>) => {
      const [form] = Form.useForm<TValues>()
      return {
        form,
        isOpen: true,
        isValid: true,
        isSaving: false,
        handleOk: async () => {
          const values = await form.validateFields().catch(() => null)
          if (values && (await onSubmit(values, form))) onComplete()
        },
        handleCancel: vi.fn(),
      }
    },
  }
})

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
vi.mock('@/src/store/features/common/kpis-api', () => ({
  useChangeKpiSourceMutation: () => [mockChangeSource],
  useGetKpiMetricsQuery: () => ({
    data: [
      metric(),
      metric({
        code: 'work.team-velocity',
        name: 'Team velocity',
        supportedWindows: [KpiWindowKind.PerPeriod],
      }),
    ],
    isLoading: false,
  }),
}))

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
    mockChangeSource.mockReset()
    mockSuccess.mockReset()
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
})
