import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { OidcProviderType } from '@/src/services/api/wayd.schemas'
import CreateOidcProviderForm from './create-oidc-provider-form'

const mockError = vi.fn()
const mockHasPermissionClaim = vi.fn((_claim: string) => true)
const createOidcProvider = vi.fn()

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

// The create mutation only; the slice's other hooks are unused here.
vi.mock(
  import('@/src/store/features/user-management/oidc-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateOidcProviderMutation: (() => [
      createOidcProvider,
    ]) as unknown as typeof import('@/src/store/features/user-management/oidc-providers-api').useCreateOidcProviderMutation,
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

const renderForm = (onFormComplete = vi.fn()) =>
  render(
    <CreateOidcProviderForm
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )

const chooseProviderType = (label: string) => {
  fireEvent.mouseDown(screen.getByRole('combobox', { name: /^Provider Type/ }))
  fireEvent.click(screen.getByTitle(label))
}

const nameInput = () => screen.getByLabelText('Name') as HTMLInputElement

const type = (label: string, value: string) =>
  fireEvent.change(screen.getByLabelText(label), { target: { value } })

/** Fills every field a generic OIDC provider requires. */
const fillRequired = () => {
  type('Name', 'okta')
  type('Display Name', 'Okta')
  type('Authority', 'https://login.example.com')
  type('Client ID', 'client')
  type('Audience', 'api')
}

const create = () =>
  act(async () => {
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))
  })

beforeEach(() => {
  vi.clearAllMocks()
  mockHasPermissionClaim.mockImplementation(() => true)
  createOidcProvider.mockReturnValue({
    unwrap: () => Promise.resolve({ id: 'new-id' }),
  })
})

describe('CreateOidcProviderForm', () => {
  it('asks for the provider type before the name', () => {
    // Arrange / Act
    renderForm()

    // Assert
    const labels = Array.from(
      document.querySelectorAll('.ant-form-item-label label'),
    ).map((label) => label.textContent)
    expect(labels.slice(0, 2)).toEqual(['Provider Type', 'Name'])
  })

  it('leaves the name editable and empty for a generic OIDC provider', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(nameInput()).toBeEnabled()
    expect(nameInput()).toHaveValue('')
  })

  it('fixes the name of a Microsoft Entra ID provider to MicrosoftEntraId', async () => {
    // Arrange — the API recognises an Entra provider only by this name.
    renderForm()

    // Act
    chooseProviderType('Microsoft Entra ID')

    // Assert
    expect(nameInput()).toHaveValue('MicrosoftEntraId')
    expect(nameInput()).toBeDisabled()
  })

  it('sends the Entra name with the request', async () => {
    // Arrange
    renderForm()
    chooseProviderType('Microsoft Entra ID')
    type('Display Name', 'Contoso')
    type('Authority', 'https://login.example.com')
    type('Client ID', 'client')
    type('Audience', 'api')
    await userEvent.click(
      screen.getByRole('button', { name: 'Add tenant ID and press Enter' }),
    )
    await userEvent.type(
      screen.getByPlaceholderText('Add tenant ID and press Enter'),
      'tenant-1{Enter}',
    )

    // Act
    await create()

    // Assert
    expect(createOidcProvider).toHaveBeenCalledTimes(1)
    expect(createOidcProvider.mock.calls[0][0]).toMatchObject({
      name: 'MicrosoftEntraId',
      providerType: OidcProviderType.MicrosoftEntraId,
      allowedTenantIds: ['tenant-1'],
    })
  })

  it('clears and unlocks the name when switching back to generic OIDC', () => {
    // Arrange
    renderForm()
    chooseProviderType('Microsoft Entra ID')

    // Act
    chooseProviderType('Generic OIDC')

    // Assert — the Entra name would fail the generic name rule, so it is not kept.
    expect(nameInput()).toBeEnabled()
    expect(nameInput()).toHaveValue('')
  })

  it('creates the provider and closes', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)
    fillRequired()

    // Act
    await create()

    // Assert
    expect(createOidcProvider.mock.calls[0][0]).toMatchObject({
      name: 'okta',
      displayName: 'Okta',
      providerType: OidcProviderType.GenericOidc,
    })
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    createOidcProvider.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Authority: ['The authority is not reachable.'] },
          }),
        ),
    })
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)
    fillRequired()

    // Act
    await create()

    // Assert
    expect(
      await screen.findByText('The authority is not reachable.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An error occurred while creating the identity provider.'),
  )(
    'says once why the save failed and stays open: %s',
    async (_, error, toast) => {
      // Arrange
      createOidcProvider.mockReturnValue({
        unwrap: () => Promise.reject(error),
      })
      const onFormComplete = vi.fn()
      renderForm(onFormComplete)
      fillRequired()

      // Act
      await create()

      // Assert
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it('does not open without the create permission', () => {
    // Arrange
    mockHasPermissionClaim.mockImplementation(
      (claim) => claim !== 'Permissions.OidcProviders.Create',
    )

    // Act
    renderForm()

    // Assert
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
