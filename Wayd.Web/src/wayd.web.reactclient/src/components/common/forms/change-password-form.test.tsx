import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import ChangePasswordForm from './change-password-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockLogout = vi.fn()

// The permission check the hook makes, and the sign-out a change ends in.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true, logout: mockLogout }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the form shows; the rest of the message API is unused.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: mockSuccess }),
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

// The real useModalForm, reporting the form valid so OK is enabled under jsdom.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockChangePassword = vi.fn()

// The mutation alone; what it sends is asserted through this stub.
vi.mock(
  import('@/src/store/features/user-management/profile-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useChangePasswordMutation: () => [mockChangePassword],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/profile-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/profile-api')
    >),
  }),
)

const FALLBACK = 'Failed to change the password.'

const fillAndSubmit = async () => {
  await userEvent.type(screen.getByLabelText('Current Password'), 'OldPass1')
  await userEvent.type(screen.getByLabelText('New Password'), 'NewPass12')
  await userEvent.type(
    screen.getByLabelText('Confirm New Password'),
    'NewPass12',
  )
  await userEvent.click(screen.getByRole('button', { name: 'Change Password' }))
}

const failWith = (error: unknown) =>
  mockChangePassword.mockReturnValue({ unwrap: () => Promise.reject(error) })

describe('ChangePasswordForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    // Sign-out waits 1500ms on a timer; real time still drives user-event.
    vi.useFakeTimers({ shouldAdvanceTime: true })
    mockChangePassword.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('sends the current and new passwords, completes, then signs out', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    render(
      <ChangePasswordForm
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    await fillAndSubmit()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockChangePassword).toHaveBeenCalledWith({
      currentPassword: 'OldPass1',
      newPassword: 'NewPass12',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Password changed successfully. You will be logged out.',
    )
    expect(mockError).not.toHaveBeenCalled()
    await vi.advanceTimersByTimeAsync(1500)
    expect(mockLogout).toHaveBeenCalledTimes(1)
  })

  it('marks the current password when a 422 names it, and stays open', async () => {
    // Arrange
    failWith(
      refused({
        status: 422,
        errors: { CurrentPassword: ['Current password is required.'] },
      }),
    )
    const onFormComplete = vi.fn()
    render(
      <ChangePasswordForm
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    await fillAndSubmit()

    // Assert
    expect(
      await screen.findByText('Current password is required.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
    await vi.advanceTimersByTimeAsync(1500)
    expect(mockLogout).not.toHaveBeenCalled()
  })

  it.each(failedSubmits(FALLBACK))(
    'stays open when %s, with one toast',
    async (_, error, toast) => {
      // Arrange
      failWith(error)
      const onFormComplete = vi.fn()
      render(
        <ChangePasswordForm
          onFormComplete={onFormComplete}
          onFormCancel={vi.fn()}
        />,
      )

      // Act
      await fillAndSubmit()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledTimes(1))
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
      expect(mockSuccess).not.toHaveBeenCalled()
      await vi.advanceTimersByTimeAsync(1500)
      expect(mockLogout).not.toHaveBeenCalled()
    },
  )
})
