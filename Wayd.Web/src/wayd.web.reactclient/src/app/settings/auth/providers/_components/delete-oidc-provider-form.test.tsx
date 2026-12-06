import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { OidcProviderListItemDto } from '@/src/services/api/wayd.schemas'
import DeleteOidcProviderForm from './delete-oidc-provider-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_claim: string) => true)
const deleteOidcProvider = vi.fn()

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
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

// The delete mutation only; the slice's other hooks are unused here.
vi.mock(
  import('@/src/store/features/user-management/oidc-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteOidcProviderMutation: (() => [
      deleteOidcProvider,
    ]) as unknown as typeof import('@/src/store/features/user-management/oidc-providers-api').useDeleteOidcProviderMutation,
  }),
)

const provider = {
  id: 'p-7',
  name: 'okta',
  displayName: 'Okta',
} as OidcProviderListItemDto

const renderForm = (onFormComplete = vi.fn(), onFormCancel = vi.fn()) =>
  render(
    <DeleteOidcProviderForm
      provider={provider}
      onFormComplete={onFormComplete}
      onFormCancel={onFormCancel}
    />,
  )

const confirmDelete = () =>
  act(async () => {
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))
  })

describe('DeleteOidcProviderForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockImplementation(() => true)
  })

  it('deletes the provider and closes', async () => {
    // Arrange
    deleteOidcProvider.mockResolvedValue({ data: null })
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)

    // Act
    await confirmDelete()

    // Assert
    expect(deleteOidcProvider).toHaveBeenCalledWith('p-7')
    expect(mockSuccess).toHaveBeenCalledTimes(1)
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('says how many users still sign in through it when the API refuses for that reason', async () => {
    // Arrange — this 409 carries a count, not problem details.
    deleteOidcProvider.mockResolvedValue({
      error: refused({
        status: 409,
        activeIdentityCount: 3,
        deleted: false,
      } as never),
    })
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)

    // Act
    await confirmDelete()

    // Assert
    expect(
      await screen.findByText('Cannot Delete Identity Provider'),
    ).toBeInTheDocument()
    expect(screen.getByText('3')).toBeInTheDocument()
    expect(mockError).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An unexpected error occurred while deleting the identity provider.',
    ),
  )(
    'says once why the delete failed and stays open: %s',
    async (_, error, toast) => {
      // Arrange
      deleteOidcProvider.mockResolvedValue({ error })
      const onFormComplete = vi.fn()
      renderForm(onFormComplete)

      // Act
      await confirmDelete()

      // Assert
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it('does not open without the delete permission', () => {
    // Arrange
    mockHasPermissionClaim.mockImplementation(
      (claim) => claim !== 'Permissions.OidcProviders.Delete',
    )
    const onFormCancel = vi.fn()

    // Act
    renderForm(vi.fn(), onFormCancel)

    // Assert
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(onFormCancel).toHaveBeenCalledTimes(1)
  })
})
