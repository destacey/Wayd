import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import CreateUserForm from './create-user-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the form shows.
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

// The real useModalForm, reporting the form valid because jsdom never refires useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockCreateUser = vi.fn()
const mockUseGetEntraTenantIdsQuery = vi.fn()
// The create the form submits, the users whose employee links it leaves out, and the Entra tenants.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useCreateUserMutation: () => [mockCreateUser],
      useGetUsersQuery: () => ({ data: [] }),
      useGetEntraTenantIdsQuery: (...args: unknown[]) =>
        mockUseGetEntraTenantIdsQuery(...args),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/users-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/users-api')
    >),
  }),
)

// One role to pick.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetRolesQuery: () => ({
        data: [{ id: 'r-1', name: 'Basic' }],
        isLoading: false,
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/roles-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/roles-api')
    >),
  }),
)

// No employees to link.
vi.mock(
  import('@/src/store/features/organizations/employee-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetEmployeesQuery: () => ({ data: [], isLoading: false }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/organizations/employee-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/organizations/employee-api')
    >),
  }),
)

const onFormCreate = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <CreateUserForm onFormCreate={onFormCreate} onFormCancel={vi.fn()} />,
    ),
  )

const arrangeTenants = (tenantIds: string[]) =>
  mockUseGetEntraTenantIdsQuery.mockImplementation(
    (_: unknown, options?: { skip?: boolean }) => ({
      data: options?.skip ? undefined : tenantIds,
    }),
  )

/** Fills the required fields for an Entra user on a single-tenant provider. */
const fillAndCreate = async () => {
  await userEvent.type(
    screen.getByLabelText('Email / Username'),
    'grace@example.com',
  )
  await userEvent.type(screen.getByLabelText('First Name'), 'Grace')
  await userEvent.type(screen.getByLabelText('Last Name'), 'Hopper')
  await userEvent.click(screen.getByLabelText('Roles'))
  await userEvent.click(await screen.findByTitle('Basic'))
  await userEvent.click(screen.getByRole('button', { name: 'Create' }))
}

describe('CreateUserForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    arrangeTenants(['tenant-a'])
    mockCreateUser.mockReturnValue({ unwrap: () => Promise.resolve('u-9') })
  })

  it('asks for the sign-in tenant when the Entra provider allows several', async () => {
    // Arrange
    arrangeTenants(['tenant-a', 'tenant-b'])

    // Act
    await renderForm()

    // Assert
    expect(await screen.findByText('Sign-in Tenant')).toBeInTheDocument()
  })

  it('does not ask for a tenant when the Entra provider allows only one', async () => {
    // Act
    await renderForm()

    // Assert
    await screen.findByText('Login Provider')
    expect(screen.queryByText('Sign-in Tenant')).not.toBeInTheDocument()
    expect(screen.queryByText(/isn't configured/)).not.toBeInTheDocument()
  })

  it('warns when Microsoft Entra ID is not configured', async () => {
    // Arrange
    arrangeTenants([])

    // Act
    await renderForm()

    // Assert
    expect(
      await screen.findByText(/Microsoft Entra ID isn't configured/),
    ).toBeInTheDocument()
    expect(screen.queryByText('Sign-in Tenant')).not.toBeInTheDocument()
  })

  it('creates the user with the roles chosen and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await fillAndCreate()

    // Assert
    expect(mockCreateUser).toHaveBeenCalledWith(
      expect.objectContaining({
        email: 'grace@example.com',
        loginProvider: 'MicrosoftEntraId',
        roleNames: ['Basic'],
      }),
    )
    expect(mockSuccess).toHaveBeenCalledWith('Successfully created user.')
    expect(onFormCreate).toHaveBeenCalledTimes(1)
  })

  it('marks the roles field for a 422 on roleNames and stays open', async () => {
    // Arrange — the request property is roleNames; the field is roles.
    mockCreateUser.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { RoleNames: ['The Basic role does not exist.'] },
          }),
        ),
    })
    await renderForm()

    // Act
    await fillAndCreate()

    // Assert
    expect(
      await screen.findByText('The Basic role does not exist.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormCreate).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while creating the user.'),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    mockCreateUser.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await fillAndCreate()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormCreate).not.toHaveBeenCalled()
  })
})
