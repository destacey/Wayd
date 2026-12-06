import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import ChangeWorkProcessIsActiveForm from './change-work-process-isactive-form'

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
const mockHasPermissionClaim = vi.fn()
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: mockHasPermissionClaim,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const mockChange = vi.fn()
vi.mock(
  import('@/src/store/features/work-management/work-process-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useChangeWorkProcessIsActiveMutation: (() => [
      mockChange,
    ]) as unknown as typeof import('@/src/store/features/work-management/work-process-api').useChangeWorkProcessIsActiveMutation,
  }),
)

const problem = (status: number, detail?: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/work-processes/wp-1/deactivate',
  headers: {},
  detail,
})

const renderForm = (isActive = true) => {
  const onFormSave = vi.fn()
  render(
    <ChangeWorkProcessIsActiveForm
      workProcessId="wp-1"
      workProcessName="Agile"
      isActive={isActive}
      onFormSave={onFormSave}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormSave }
}

describe('ChangeWorkProcessIsActiveForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
  })

  it('deactivates an active work process and completes', async () => {
    // Arrange
    mockChange.mockResolvedValue({ data: null })
    const { onFormSave } = renderForm(true)

    // Act
    await act(() =>
      userEvent.click(screen.getByRole('button', { name: 'Deactivate' })),
    )

    // Assert
    await waitFor(() => expect(onFormSave).toHaveBeenCalledTimes(1))
    expect(mockChange).toHaveBeenCalledWith({ id: 'wp-1', isActive: false })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully deactivated work process.',
    )
  })

  it('asks for the permission the API requires', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.WorkProcesses.Update',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      problem(400, 'The work process is used by an active workspace.'),
      'The work process is used by an active workspace.',
    ],
    [
      "a 500 shows the form's message",
      problem(500, 'DbUpdateException'),
      'An unexpected error occurred while deactivating the work process.',
    ],
    [
      "a network failure shows the form's message",
      new TypeError('Failed to fetch'),
      'An unexpected error occurred while deactivating the work process.',
    ],
  ])('stays open when the change fails: %s', async (_, error, shown) => {
    // Arrange
    mockChange.mockResolvedValue({ error })
    const { onFormSave } = renderForm(true)

    // Act
    await act(() =>
      userEvent.click(screen.getByRole('button', { name: 'Deactivate' })),
    )

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormSave).not.toHaveBeenCalled()
  })
})
