import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import RevokeAllSessionsForm from './revoke-all-sessions-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn(() => false)
const mockMutation = vi.fn()
const mockLogout = vi.fn()

// A caller holding no permission at all, to show the dialog asks for none. Not spread from the real module, which would bind the hooks to the real useAuth.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  ...({
    default: () => ({
      hasPermissionClaim: mockHasPermissionClaim,
      logout: mockLogout,
    }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the dialog and its hook show.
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

// The sign-out-everywhere call alone; the dialog reads nothing else from the slice.
vi.mock(
  import('@/src/store/features/user-management/user-sessions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useRevokeAllSessionsMutation: () => [mockMutation],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/user-sessions-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/user-sessions-api')
    >),
  }),
)

const renderDialog = () => {
  const onFormComplete = vi.fn()
  render(
    <RevokeAllSessionsForm
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = async () => {
  await userEvent.click(
    screen.getByRole('button', { name: 'Sign out everywhere' }),
  )
}

describe('RevokeAllSessionsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('signs out everywhere, then this device', async () => {
    // Arrange
    mockMutation.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const { onFormComplete } = renderDialog()

    // Act
    await confirm()

    // Assert
    expect(mockMutation).toHaveBeenCalledTimes(1)
    expect(mockLogout).toHaveBeenCalledTimes(1)
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it.each(failedSubmits('Unable to sign out all devices. Please try again.'))(
    'stays signed in, with one toast, when the call fails: %s',
    async (_, error, toast) => {
      // Arrange
      mockMutation.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const { onFormComplete } = renderDialog()

      // Act
      await confirm()

      // Assert
      expect(mockLogout).not.toHaveBeenCalled()
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
