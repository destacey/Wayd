import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import { asInstant } from '@/src/utils/instant'
import RevokeSessionForm from './revoke-session-form'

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

// The revoke call alone; the dialog reads nothing else from the slice.
vi.mock(
  import('@/src/store/features/user-management/user-sessions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useRevokeSessionMutation: () => [mockMutation],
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

const session = (overrides: Record<string, unknown> = {}) => ({
  id: 's-2',
  deviceLabel: 'Safari on iPhone',
  createdAt: asInstant('2026-03-01T12:00:00Z'),
  lastUsedAt: asInstant('2026-03-01T12:30:00Z'),
  expiresAt: asInstant('2026-03-08T12:00:00Z'),
  isCurrent: false,
  ...overrides,
})

const renderDialog = (overrides: Record<string, unknown> = {}) => {
  const onFormComplete = vi.fn()
  render(
    <RevokeSessionForm
      session={session(overrides) as never}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

describe('RevokeSessionForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('signs out another session and closes', async () => {
    // Arrange
    mockMutation.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const { onFormComplete } = renderDialog()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Sign out' }))

    // Assert
    expect(mockMutation).toHaveBeenCalledWith('s-2')
    expect(mockSuccess).toHaveBeenCalledWith('Session signed out.')
    expect(mockLogout).not.toHaveBeenCalled()
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('signs this device out through logout, not the revoke call', async () => {
    // Arrange
    const { onFormComplete } = renderDialog({ isCurrent: true })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Sign out' }))

    // Assert
    expect(mockLogout).toHaveBeenCalledTimes(1)
    expect(mockMutation).not.toHaveBeenCalled()
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('names a connected application by its client host', async () => {
    // Arrange
    mockMutation.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    renderDialog({ clientId: 'https://tools.acme.example/oauth/client.json' })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Disconnect' }))

    // Assert
    expect(screen.getByText(/tools\.acme\.example/)).toBeInTheDocument()
    expect(mockSuccess).toHaveBeenCalledWith('Application disconnected.')
  })

  it.each(failedSubmits('Unable to sign out that session. Please try again.'))(
    'shows one toast and stays open when the sign-out fails: %s',
    async (_, error, toast) => {
      // Arrange
      mockMutation.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const { onFormComplete } = renderDialog()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Sign out' }))

      // Assert
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
      expect(screen.getByRole('dialog')).toBeInTheDocument()
    },
  )
})
