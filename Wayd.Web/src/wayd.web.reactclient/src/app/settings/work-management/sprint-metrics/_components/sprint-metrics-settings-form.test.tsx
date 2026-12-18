import { act, fireEvent, render, screen } from '@testing-library/react'
import { SprintMetricsSettingsDto } from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import SprintMetricsSettingsForm, {
  SprintMetricsSettingsFormProps,
} from './sprint-metrics-settings-form'

const mockUpdate = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

// Only the save call.
vi.mock(
  import('@/src/store/features/admin/system-settings-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateSprintMetricsSettingsMutation: () => [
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

const settings: SprintMetricsSettingsDto = { sprintWindow: 7 }

const renderForm = (overrides: Partial<SprintMetricsSettingsFormProps> = {}) =>
  render(
    <SprintMetricsSettingsForm
      settings={settings}
      isLoading={false}
      canUpdate={true}
      {...overrides}
    />,
  )

const sprintWindowInput = () =>
  screen.getByRole('spinbutton', { name: 'Sprint window (sprints)' })

// antd validates and draws a field's errors from timers. They must fire inside
// act: outside it React hands the update to a scheduler the test setup never
// runs, so the error would never draw.
const editAndSave = async (sprintWindow: string) => {
  fireEvent.change(sprintWindowInput(), { target: { value: sprintWindow } })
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

describe('SprintMetricsSettingsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUpdate.mockReturnValue(resolves())
  })

  it('shows the saved value', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(sprintWindowInput()).toHaveValue('7')
  })

  it('keeps Save disabled until the value changes', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('saves the edited value', async () => {
    // Arrange
    renderForm()

    // Act
    await editAndSave('5')

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith({ sprintWindow: 5 })
    expect(mockSuccess).toHaveBeenCalledWith('Sprint metrics settings saved.')
    expect(mockError).not.toHaveBeenCalled()
  })

  it('marks the field a 422 names', async () => {
    // Arrange
    mockUpdate.mockReturnValue(
      rejects(
        refused({
          status: 422,
          errors: {
            SprintWindow: ["'Sprint Window' must be between 3 and 12."],
          },
        }),
      ),
    )
    renderForm()

    // Act
    await editAndSave('5')

    // Assert
    expect(
      screen.getByText("'Sprint Window' must be between 3 and 12."),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while saving the sprint metrics settings.',
    ),
  )('%s once', async (_, error, toast) => {
    // Arrange
    mockUpdate.mockReturnValue(rejects(error))
    renderForm()

    // Act
    await editAndSave('5')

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
    expect(sprintWindowInput()).toBeDisabled()
  })
})
