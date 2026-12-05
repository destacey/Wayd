import { render } from '@testing-library/react'
import type { FormInstance } from 'antd'
import dayjs from 'dayjs'
import type { ApiResponseError } from '@/src/services/api-response-error'
import { TimeAwayReason } from '@/src/services/api/wayd.schemas'
import type { UseModalFormOptions } from '@/src/hooks'
import { formErrorFeedback, toFormErrors } from '@/src/utils'
import TimeAwayForm, {
  fieldForError,
  timeAwayRequestFor,
  type TimeAwayFormValues,
} from './time-away-form'
import { asCalendarDate } from '@/src/utils/calendar-date'

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: vi.fn(),
    error: vi.fn(),
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The hook's handling of a failed submit has its own suite; this one checks
// that the form hands the hook what the mutation failed with, and where a
// share error belongs.
const captured: { options?: UseModalFormOptions<TimeAwayFormValues> } = {}
vi.mock(import('@/src/hooks'), async (importOriginal) => {
  const { Form } = await vi.importActual<typeof import('antd')>('antd')
  return {
    ...(await importOriginal()),
    useModalForm: (<TValues,>(options: UseModalFormOptions<TValues>) => {
      captured.options =
        options as unknown as UseModalFormOptions<TimeAwayFormValues>
      const [form] = Form.useForm<TValues>()
      return {
        form,
        isOpen: true,
        isValid: true,
        isSaving: false,
        handleOk: vi.fn(),
        handleCancel: vi.fn(),
      }
    }) as unknown as typeof import('@/src/hooks').useModalForm,
  }
})

const mockRecord = vi.fn()
vi.mock(
  import('@/src/store/features/organization/employee-time-away-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetTimeAwayReasonsQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/organization/employee-time-away-api').useGetTimeAwayReasonsQuery,
    useRecordEmployeeTimeAwayMutation: (() => [
      mockRecord,
    ]) as unknown as typeof import('@/src/store/features/organization/employee-time-away-api').useRecordEmployeeTimeAwayMutation,
    useChangeEmployeeTimeAwayMutation: (() => [
      vi.fn(),
    ]) as unknown as typeof import('@/src/store/features/organization/employee-time-away-api').useChangeEmployeeTimeAwayMutation,
  }),
)

const invalid: ApiResponseError = {
  kind: 'api-response',
  status: 422,
  url: '/api/organization/employees/employee-1/time-away',
  headers: {},
  errors: { PercentAway: ['Time away must be more than none of a day.'] },
}

const valuesIn = (duration: TimeAwayFormValues['duration']) => ({
  dates: [
    dayjs(asCalendarDate('2027-02-01')),
    dayjs(asCalendarDate('2027-02-01')),
  ] as TimeAwayFormValues['dates'],
  duration,
  hours: duration === 'hours' ? 0 : undefined,
  reason: TimeAwayReason.Training,
})

const renderForm = () =>
  render(
    <TimeAwayForm
      employeeId="employee-1"
      workingDayHours={8}
      onFormComplete={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )

describe('timeAwayRequestFor', () => {
  it('sends the days as calendar dates with the share and the reason', () => {
    // Arrange
    const values: TimeAwayFormValues = {
      dates: [
        dayjs(asCalendarDate('2027-02-01')),
        dayjs(asCalendarDate('2027-02-05')),
      ],
      duration: 'half',
      reason: TimeAwayReason.Training,
    }

    // Act
    const request = timeAwayRequestFor(values, 8)

    // Assert
    expect(request).toEqual({
      start: '2027-02-01',
      end: '2027-02-05',
      percentAway: 50,
      reason: 'Training',
    })
  })

  it('sends hours away as the share of the working day they are', () => {
    // Arrange
    const values: TimeAwayFormValues = {
      dates: [
        dayjs(asCalendarDate('2027-02-01')),
        dayjs(asCalendarDate('2027-02-01')),
      ],
      duration: 'hours',
      hours: 2,
      reason: TimeAwayReason.Other,
    }

    // Act
    const request = timeAwayRequestFor(values, 8)

    // Assert
    expect(request.percentAway).toBe(25)
  })

  it('keeps the day picked late in the evening, whatever the time zone', () => {
    // Arrange
    const values: TimeAwayFormValues = {
      dates: [dayjs('2027-02-01T23:30:00'), dayjs('2027-02-01T23:30:00')],
      duration: 'full',
      reason: TimeAwayReason.PaidTimeOff,
    }

    // Act
    const request = timeAwayRequestFor(values, 8)

    // Assert
    expect(request.start).toBe('2027-02-01')
    expect(request.end).toBe('2027-02-01')
  })
})

describe('fieldForError', () => {
  it('shows a date error on the date range', () => {
    // Arrange
    const errors = { End: ['Time away cannot end before it starts.'] }

    // Act
    const fields = toFormErrors(errors, { fieldFor: fieldForError('full') })

    // Assert
    expect(fields).toEqual([
      { name: 'dates', errors: ['Time away cannot end before it starts.'] },
    ])
  })

  it('shows a share error on the hours when they were entered', () => {
    // Arrange
    const fieldFor = fieldForError('hours')

    // Act
    const field = fieldFor('percentAway')

    // Assert
    expect(field).toBe('hours')
  })

  it('shows a share error on the duration otherwise', () => {
    // Arrange
    const fieldFor = fieldForError('half')

    // Act
    const field = fieldFor('percentAway')

    // Assert
    expect(field).toBe('duration')
  })
})

describe('TimeAwayForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    captured.options = undefined
  })

  it('throws what the mutation failed with, leaving the message to the hook', async () => {
    // Arrange
    mockRecord.mockResolvedValue({ error: invalid })
    renderForm()

    // Act
    const result = captured.options!.onSubmit(
      valuesIn('full'),
      // The form never reads the form instance it is handed.
      {} as FormInstance<TimeAwayFormValues>,
    )

    // Assert
    await expect(result).rejects.toBe(invalid)
  })

  it.each([
    ['hours', 'hours'],
    ['half', 'duration'],
  ] as const)(
    'places a share error by the duration submitted: %s on %s',
    async (duration, field) => {
      // Arrange
      mockRecord.mockResolvedValue({ error: invalid })
      renderForm()
      await captured
        .options!.onSubmit(
          valuesIn(duration),
          {} as FormInstance<TimeAwayFormValues>,
        )
        .catch(() => {})

      // Act
      const { fields } = formErrorFeedback(invalid, 'Failed.', {
        fieldFor: captured.options!.fieldFor,
      })

      // Assert
      expect(fields).toEqual([
        expect.objectContaining({
          name: field,
          errors: ['Time away must be more than none of a day.'],
        }),
      ])
    },
  )
})
