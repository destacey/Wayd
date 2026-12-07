import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { OidcProviderDto } from '@/src/services/api/wayd.schemas'
import EditOidcProviderForm from './edit-oidc-provider-form'

const mockError = vi.fn()
const mockHasPermissionClaim = vi.fn((_claim: string) => true)
const updateOidcProvider = vi.fn()
const refetchProvider = vi.fn()

let providerQuery: {
  data?: OidcProviderDto
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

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
      useMessage: () => ({ error: mockError, success: vi.fn() }),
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

// The real useModalForm, reporting the form valid: jsdom never refires Form.useWatch after typing.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// The provider as the test sets it, and the update mutation.
vi.mock(
  import('@/src/store/features/user-management/oidc-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetOidcProviderQuery: () => ({
        isLoading: false,
        isFetching: false,
        ...providerQuery,
        refetch: refetchProvider,
      }),
      useUpdateOidcProviderMutation: () => [updateOidcProvider],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/oidc-providers-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/oidc-providers-api')
    >),
  }),
)

// No roles: the default role field shows only with auto-registration on.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetRolesQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/user-management/roles-api').useGetRolesQuery,
  }),
)

const provider: OidcProviderDto = {
  id: 'p-7',
  name: 'okta',
  displayName: 'Okta',
  providerType: 'GenericOidc',
  authority: 'https://login.example.com',
  clientId: 'client',
  audience: 'api',
  scopes: ['openid'],
  clockSkewSeconds: 60,
  isEnabled: true,
  allowAutoRegistration: false,
}

const renderForm = async (onFormComplete = vi.fn()) => {
  await act(async () => {
    render(
      <EditOidcProviderForm
        providerId="p-7"
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
  })
}

const save = () =>
  act(async () => {
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
  })

describe('EditOidcProviderForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockImplementation(() => true)
    providerQuery = { data: provider }
    updateOidcProvider.mockReturnValue({
      unwrap: () => Promise.resolve(null),
    })
  })

  it('saves the provider and closes', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)

    // Act
    await save()

    // Assert
    expect(updateOidcProvider.mock.calls[0][0]).toMatchObject({
      id: 'p-7',
      displayName: 'Okta',
      authority: 'https://login.example.com',
    })
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    updateOidcProvider.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { DisplayName: ['The display name is taken.'] },
          }),
        ),
    })
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)

    // Act
    await save()

    // Assert
    expect(
      await screen.findByText('The display name is taken.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An error occurred while updating the identity provider.'),
  )(
    'says once why the save failed and stays open: %s',
    async (_, error, toast) => {
      // Arrange
      updateOidcProvider.mockReturnValue({
        unwrap: () => Promise.reject(error),
      })
      const onFormComplete = vi.fn()
      await renderForm(onFormComplete)

      // Act
      await save()

      // Assert
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it('offers a retry and holds Save when the provider fails to load', async () => {
    // Arrange — saving now would send blank settings.
    providerQuery = { error: refused({ status: 500 }) }
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the identity provider.'),
    ).toBeInTheDocument()
    expect(refetchProvider).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('holds Save after a failed reload of a provider it had loaded', async () => {
    // Arrange — the fields hold the copy from before the failure.
    providerQuery = { data: provider, error: refused({ status: 500 }) }

    // Act
    await renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })

  it('keeps the failure up, its Retry spinning, while a retry runs', async () => {
    // Arrange
    providerQuery = { error: refused({ status: 500 }), isFetching: true }

    // Act
    await renderForm()

    // Assert
    expect(
      screen.getByText('Failed to load the identity provider.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })
})
