import { act, fireEvent, render, screen } from '@testing-library/react'
import {
  IsoDayOfWeek,
  SchedulingSettingsDto,
} from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import SchedulingSettingsForm, {
  SchedulingSettingsFormProps,
} from './scheduling-settings-form'

const mockUpdate = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

// Only the save call.
vi.mock(
  import('@/src/store/features/admin/system-settings-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateSchedulingSettingsMutation: () => [
        mockUpdate,
        { isLoading: false },
      ],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/system-settings-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/system-settings-api')
    >),
  }),
)

// The permission check that decides whether the calendar picker is offered.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The holiday calendars the form offers.
vi.mock(
  import('@/src/store/features/organization/holiday-calendars-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetHolidayCalendarsQuery: () => ({
        data: [
          {
            id: 'cal-us',
            key: 1,
            name: 'United States',
            holidayCount: 11,
            isDefault: false,
          },
        ],
        isLoading: false,
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/organization/holiday-calendars-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/organization/holiday-calendars-api')
    >),
  }),
)

// Only the toasts the form shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ success: mockSuccess, error: mockError }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

const resolves = (value: unknown = null) => ({
  unwrap: () => Promise.resolve(value),
})
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const settings: SchedulingSettingsDto = {
  defaultCommitmentGraceDays: 1,
  workingDayHours: 7.5,
  defaultWorkingDays: [
    IsoDayOfWeek.Monday,
    IsoDayOfWeek.Tuesday,
    IsoDayOfWeek.Wednesday,
    IsoDayOfWeek.Thursday,
    IsoDayOfWeek.Friday,
  ],
}

const renderForm = (overrides: Partial<SchedulingSettingsFormProps> = {}) =>
  render(
    <SchedulingSettingsForm
      settings={settings}
      isLoading={false}
      canUpdate={true}
      {...overrides}
    />,
  )

const graceDaysInput = () =>
  screen.getByRole('spinbutton', {
    name: 'Default commitment grace period (days)',
  })

// antd validates and draws a field's errors from timers. They must fire inside
// act: outside it React hands the update to a scheduler the test setup never
// runs, so the error would never draw.
const save = async () => {
  vi.useFakeTimers()
  try {
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Save' }))
      await vi.advanceTimersByTimeAsync(100)
    })
    await act(async () => {
      await vi.advanceTimersByTimeAsync(100)
    })
  } finally {
    vi.useRealTimers()
  }
}

describe('SchedulingSettingsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUpdate.mockReturnValue(resolves())
  })

  it('shows the saved values', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(graceDaysInput()).toHaveValue('1')
  })

  it('keeps Save disabled until a value changes', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('saves the edited values', async () => {
    // Arrange
    renderForm()

    // Act
    fireEvent.change(graceDaysInput(), { target: { value: '3' } })
    await save()

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith({
      defaultCommitmentGraceDays: 3,
      defaultWorkingDays: settings.defaultWorkingDays,
      workingDayHours: 7.5,
    })
    expect(mockSuccess).toHaveBeenCalledWith('Scheduling settings saved.')
  })

  it('saves a changed working week', async () => {
    // Arrange
    renderForm()

    // Act
    fireEvent.click(screen.getByRole('checkbox', { name: 'Sun' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'Fri' }))
    await save()

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({
        defaultWorkingDays: [
          IsoDayOfWeek.Monday,
          IsoDayOfWeek.Tuesday,
          IsoDayOfWeek.Wednesday,
          IsoDayOfWeek.Thursday,
          IsoDayOfWeek.Sunday,
        ],
      }),
    )
  })

  it('marks the field a 422 names', async () => {
    // Arrange
    mockUpdate.mockReturnValue(
      rejects(
        refused({
          status: 422,
          errors: {
            DefaultCommitmentGraceDays: [
              "'Default Commitment Grace Days' must be between 0 and 14.",
            ],
          },
        }),
      ),
    )
    renderForm()

    // Act
    fireEvent.change(graceDaysInput(), { target: { value: '2' } })
    await save()

    // Assert
    expect(
      screen.getByText(
        "'Default Commitment Grace Days' must be between 0 and 14.",
      ),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An error occurred while saving the scheduling settings.'),
  )('%s once', async (_, error, toast) => {
    // Arrange
    mockUpdate.mockReturnValue(rejects(error))
    renderForm()

    // Act
    fireEvent.change(graceDaysInput(), { target: { value: '2' } })
    await save()

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it('is read-only without the update permission', () => {
    // Arrange / Act
    renderForm({ canUpdate: false })

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Save' }),
    ).not.toBeInTheDocument()
    expect(graceDaysInput()).toBeDisabled()
  })
})
