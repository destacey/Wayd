import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import { PersonalAccessTokenDto } from '@/src/services/api/wayd.schemas'
import DeletePersonalAccessTokenForm from './delete-personal-access-token-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn(() => false)
const mockMutation = vi.fn()

// A caller holding no permission at all, to show the dialog asks for none. Not spread from the real module, which would bind the hooks to the real useAuth.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  ...({
    default: () => ({
      hasPermissionClaim: mockHasPermissionClaim,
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

// The delete call alone; the dialog reads nothing else from the slice.
vi.mock(
  import('@/src/store/features/user-management/personal-access-tokens-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useDeletePersonalAccessTokenMutation: () => [mockMutation],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/personal-access-tokens-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/personal-access-tokens-api')
    >),
  }),
)

const token = { id: 't-7', name: 'Reports' } as PersonalAccessTokenDto

const renderDialog = () => {
  const onFormComplete = vi.fn()
  const onFormCancel = vi.fn()
  render(
    <DeletePersonalAccessTokenForm
      token={token}
      onFormComplete={onFormComplete}
      onFormCancel={onFormCancel}
    />,
  )
  return { onFormComplete, onFormCancel }
}

const confirm = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Delete' }))
}

describe('DeletePersonalAccessTokenForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('opens for a caller with no permission claim, since the endpoint needs only a session', () => {
    // Act
    const { onFormCancel } = renderDialog()

    // Assert
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    expect(onFormCancel).not.toHaveBeenCalled()
  })

  it('deletes the token and closes', async () => {
    // Arrange
    mockMutation.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const { onFormComplete } = renderDialog()

    // Act
    await confirm()

    // Assert
    expect(mockMutation).toHaveBeenCalledWith('t-7')
    expect(mockSuccess).toHaveBeenCalledWith(
      'Token "Reports" deleted successfully',
    )
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it.each(failedSubmits('Failed to delete token'))(
    'shows one toast and stays open when the delete fails: %s',
    async (_, error, toast) => {
      // Arrange
      mockMutation.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const { onFormComplete } = renderDialog()

      // Act
      await confirm()

      // Assert
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
      expect(screen.getByRole('dialog')).toBeInTheDocument()
    },
  )
})
