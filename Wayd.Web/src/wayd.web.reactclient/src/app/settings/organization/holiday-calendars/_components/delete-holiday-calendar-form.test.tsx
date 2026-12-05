import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import DeleteHolidayCalendarForm from './delete-holiday-calendar-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const mockDelete = vi.fn()
vi.mock(
  import('@/src/store/features/organization/holiday-calendars-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteHolidayCalendarMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/organization/holiday-calendars-api').useDeleteHolidayCalendarMutation,
  }),
)

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/organization/holiday-calendars/calendar-1',
  headers: {},
  detail,
})

const calendar = { id: 'calendar-1', name: 'UK Bank Holidays' }

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteHolidayCalendarForm
      calendar={calendar}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteHolidayCalendarForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the calendar and completes', async () => {
    // Arrange
    mockDelete.mockResolvedValue({ data: null })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith('calendar-1')
    expect(mockSuccess).toHaveBeenCalledWith(
      'Holiday calendar "UK Bank Holidays" deleted.',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'The calendar is the system default.'),
      'The calendar is the system default.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An error occurred while deleting the holiday calendar.',
    ],
  ])(
    'stays open instead of claiming success when the delete fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockDelete.mockResolvedValue({ error })
      const { onFormComplete } = renderForm()

      // Act
      await confirm()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockSuccess).not.toHaveBeenCalled()
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
