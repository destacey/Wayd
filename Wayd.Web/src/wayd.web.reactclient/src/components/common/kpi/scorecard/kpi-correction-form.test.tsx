import {
  KpiMeasurementDto,
  KpiMeasurementSource,
  KpiMeasurementState,
  KpiWindowKind,
} from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactElement } from 'react'
import KpiCorrectionForm, { correctionStartValue } from './kpi-correction-form'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'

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

const mockCorrect = vi.fn()
vi.mock('@/src/store/features/common/kpis-api', () => ({
  useCorrectKpiMeasurementMutation: () => [mockCorrect],
}))

const target = {
  subjectType: 'organization.team' as const,
  subjectId: 'team-1',
  kpiId: 'kpi-1',
}

const computed: KpiMeasurementDto = {
  id: 'm-1',
  value: 3.8,
  periodStart: asCalendarDate('2026-02-16'),
  periodEnd: asCalendarDate('2026-11-08'),
  measuredOn: asCalendarDate('2026-11-09'),
  source: KpiMeasurementSource.System,
  state: KpiMeasurementState.Final,
  computedValue: 3.8,
  sampleSize: 12,
  possiblyStale: false,
}

const renderForm = async (measurement: KpiMeasurementDto = computed) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <KpiCorrectionForm
        target={target}
        measurementWindow={{
          kind: KpiWindowKind.Cumulative,
          anchorDate: asCalendarDate('2026-02-16'),
        }}
        measurement={measurement}
        suffix="days"
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
  })
  return { onFormComplete }
}

describe('KpiCorrectionForm', () => {
  beforeEach(() => {
    mockError.mockReset()
    mockCorrect.mockReset()
    mockCorrect.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('says what Wayd computed, so the person knows what they replace', async () => {
    // Act
    await renderForm()

    // Assert
    expect(
      screen.getByText(/Wayd computed 3.8 days from 12 items/),
    ).toBeInTheDocument()
  })

  it('records the corrected value and why through the correction endpoint', async () => {
    // Arrange
    const { onFormComplete } = await renderForm()
    const value = screen.getByRole('spinbutton', { name: /Value/ })
    await userEvent.clear(value)
    await userEvent.type(value, '3')
    await userEvent.type(
      screen.getByRole('textbox', { name: /Note/ }),
      'Two items mis-sized.',
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockCorrect).toHaveBeenCalledWith({
      ...target,
      measurementId: 'm-1',
      request: { value: 3, note: 'Two items mis-sized.' },
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while correcting the measurement. Please try again.',
    ),
  )('stays open when the correction fails: %s', async (_, error, shown) => {
    // Arrange
    mockCorrect.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('starts a corrected value from its correction, still naming the computed one', async () => {
    // Act
    await renderForm({
      ...computed,
      value: 3,
      source: KpiMeasurementSource.Corrected,
      note: 'Two items mis-sized.',
    })

    // Assert
    expect(screen.getByRole('spinbutton', { name: /Value/ })).toHaveValue('3')
    expect(screen.getByText(/Wayd computed 3.8 days/)).toBeInTheDocument()
  })

  it('starts from the value rounded as the grid shows it', async () => {
    // Act
    await renderForm({ ...computed, value: 3.772759664351852 })

    // Assert
    expect(screen.getByRole('spinbutton', { name: /Value/ })).toHaveValue(
      '3.77',
    )
  })

  it("keeps the person's input when the KPI behind the dialog is read again", async () => {
    // Arrange
    const props = {
      target,
      measurementWindow: {
        kind: KpiWindowKind.Cumulative,
        anchorDate: asCalendarDate('2026-02-16'),
      },
      suffix: 'days',
      onFormComplete: vi.fn(),
      onFormCancel: vi.fn(),
    }
    let rerender: (ui: ReactElement) => void = () => {}
    await act(async () => {
      ;({ rerender } = render(
        <KpiCorrectionForm {...props} measurement={computed} />,
      ))
    })
    const value = screen.getByRole('spinbutton', { name: /Value/ })
    await userEvent.clear(value)
    await userEvent.type(value, '3')

    // Act
    await act(async () =>
      rerender(<KpiCorrectionForm {...props} measurement={{ ...computed }} />),
    )

    // Assert
    expect(screen.getByRole('spinbutton', { name: /Value/ })).toHaveValue('3')
  })
})

describe('correctionStartValue', () => {
  it('rounds a value of 1 or more to two decimals, as the grid shows it', () => {
    // Act
    const start = correctionStartValue(3.772759664351852)

    // Assert
    expect(start).toBe(3.77)
  })

  it('keeps three significant digits of a small value, so it never starts as 0', () => {
    // Act
    const start = correctionStartValue(0.0012345)

    // Assert
    expect(start).toBe(0.00123)
  })
})
