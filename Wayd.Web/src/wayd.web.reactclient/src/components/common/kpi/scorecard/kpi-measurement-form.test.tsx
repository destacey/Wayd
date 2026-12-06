import {
  KpiMeasurementDto,
  KpiMeasurementSource,
  KpiMeasurementWindowDto,
  KpiPeriodRecordKind,
  KpiRollingUnit,
  KpiWindowKind,
} from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { asInstant } from '@/src/utils/instant'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import KpiMeasurementForm from './kpi-measurement-form'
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

const mockRecord = vi.fn()
const mockChange = vi.fn()
vi.mock('@/src/store/features/common/kpis-api', () => ({
  useRecordKpiMeasurementMutation: () => [mockRecord],
  useChangeKpiMeasurementMutation: () => [mockChange],
}))

const target = {
  subjectType: 'organization.team' as const,
  subjectId: 'team-1',
  kpiId: 'kpi-1',
}

const measurement = {
  id: 'm-1',
  value: 14,
  periodStart: asCalendarDate('2026-10-01'),
  periodEnd: asCalendarDate('2026-10-14'),
  periodRecordKind: KpiPeriodRecordKind.Sprint,
  periodRecordId: 'sprint-9',
  measuredOn: asCalendarDate('2026-10-15'),
  source: KpiMeasurementSource.Manual,
  sampleSize: 8,
  note: 'Sprint 9',
} as KpiMeasurementDto

const perPeriod: KpiMeasurementWindowDto = { kind: KpiWindowKind.PerPeriod }

const renderForm = async (
  measurementWindow: KpiMeasurementWindowDto = perPeriod,
  toCorrect: KpiMeasurementDto = measurement,
) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <KpiMeasurementForm
        target={target}
        measurementWindow={measurementWindow}
        suffix="items"
        measurement={toCorrect}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
  })
  return { onFormComplete }
}

describe('KpiMeasurementForm', () => {
  beforeEach(() => {
    mockError.mockReset()
    mockRecord.mockReset()
    mockChange.mockReset()
    mockChange.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('corrects a measurement, keeping the sprint it covers and the day it was taken', async () => {
    // Arrange
    const { onFormComplete } = await renderForm()
    const value = screen.getByRole('spinbutton', { name: /Value/ })
    await userEvent.clear(value)
    await userEvent.type(value, '15')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockRecord).not.toHaveBeenCalled()
    expect(mockChange).toHaveBeenCalledWith({
      ...target,
      measurementId: 'm-1',
      request: {
        value: 15,
        periodStart: '2026-10-01',
        periodEnd: '2026-10-14',
        sampleSize: 8,
        note: 'Sprint 9',
        periodRecordKind: KpiPeriodRecordKind.Sprint,
        periodRecordId: 'sprint-9',
        measuredOn: '2026-10-15',
      },
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('corrects a rolling KPI by its as-of day, sending no period', async () => {
    // Arrange
    const rolling: KpiMeasurementWindowDto = {
      kind: KpiWindowKind.Rolling,
      rollingCount: 90,
      rollingUnit: KpiRollingUnit.Days,
    }
    await renderForm(rolling, {
      ...measurement,
      periodStart: asCalendarDate('2026-07-17'),
      periodEnd: asCalendarDate('2026-10-14'),
      periodRecordKind: undefined,
      periodRecordId: undefined,
    })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(
      screen.getByText(/Last 90 days, ending on this day/),
    ).toBeInTheDocument()
    const { request } = mockChange.mock.calls[0][0]
    expect(request.asOf).toBe('2026-10-14')
    expect(request.periodStart).toBeUndefined()
    expect(request.periodEnd).toBeUndefined()
    expect(request.measuredAt).toBeUndefined()
    expect(request.measuredOn).toBe('2026-10-15')
  })

  it('lets the server work out the day measured when a correction moves the as-of day', async () => {
    // Arrange
    const rolling: KpiMeasurementWindowDto = {
      kind: KpiWindowKind.Rolling,
      rollingCount: 90,
      rollingUnit: KpiRollingUnit.Days,
    }
    await renderForm(rolling, {
      ...measurement,
      periodStart: asCalendarDate('2026-07-17'),
      periodEnd: asCalendarDate('2026-10-14'),
      periodRecordKind: undefined,
      periodRecordId: undefined,
    })
    const asOf = screen.getByRole('textbox', { name: /As of/ })
    await userEvent.clear(asOf)
    await userEvent.type(asOf, 'Oct 21, 2026{Enter}')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    const { request } = mockChange.mock.calls[0][0]
    expect(request.asOf).toBe('2026-10-21')
    expect(request.measuredOn).toBeUndefined()
  })

  it('corrects a point-in-time KPI by its moment, sending no day or period', async () => {
    // Arrange
    await renderForm(
      { kind: KpiWindowKind.PointInTime },
      {
        ...measurement,
        periodStart: asCalendarDate('2026-03-06'),
        periodEnd: asCalendarDate('2026-03-06'),
        measuredAt: asInstant('2026-03-06T21:00:00Z'),
        periodRecordKind: undefined,
        periodRecordId: undefined,
      },
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    const { request } = mockChange.mock.calls[0][0]
    expect(new Date(request.measuredAt).toISOString()).toBe(
      '2026-03-06T21:00:00.000Z',
    )
    expect(request.asOf).toBeUndefined()
    expect(request.periodStart).toBeUndefined()
  })

  it.each(
    failedSubmits(
      'An error occurred while correcting the measurement. Please try again.',
    ),
  )('stays open when the correction fails: %s', async (_, error, shown) => {
    // Arrange
    mockChange.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('shows a period error the API reports against either end on the period field', async () => {
    // Arrange
    mockChange.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: {
              'Measurement.PeriodEnd': ['The period ends before it starts.'],
            },
          }),
        ),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(
      await screen.findByText('The period ends before it starts.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
  })
})
