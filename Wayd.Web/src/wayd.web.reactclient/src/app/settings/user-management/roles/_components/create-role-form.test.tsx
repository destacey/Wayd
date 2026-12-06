import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import CreateRoleForm from './create-role-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockWarning = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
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
      useMessage: () => ({
        error: mockError,
        success: mockSuccess,
        warning: mockWarning,
      }),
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

const mockUpsertRole = vi.fn()
const mockUpdatePermissions = vi.fn()
const mockRoleToCopy = vi.fn()
// The create, the permission copy, and the role whose permissions are copied.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpsertRoleMutation: () => [mockUpsertRole],
      useUpdatePermissionsMutation: () => [mockUpdatePermissions],
      useGetRoleQuery: (_: unknown, options?: { skip?: boolean }) =>
        options?.skip
          ? { currentData: undefined, isFetching: false }
          : mockRoleToCopy(),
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

const onFormCreate = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <CreateRoleForm
        roles={[{ id: 'r-1', name: 'Basic' }]}
        onFormCreate={onFormCreate}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const nameRole = () => userEvent.type(screen.getByLabelText('Name'), 'Readers')
const copyFromBasic = async () => {
  await userEvent.click(screen.getByLabelText('Copy Permissions From'))
  await userEvent.click(await screen.findByTitle('Basic'))
}
const create = () =>
  userEvent.click(screen.getByRole('button', { name: 'Create' }))

describe('CreateRoleForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUpsertRole.mockReturnValue({ unwrap: () => Promise.resolve('r-9') })
    mockUpdatePermissions.mockReturnValue({
      unwrap: () => Promise.resolve(null),
    })
    mockRoleToCopy.mockReturnValue({
      currentData: {
        id: 'r-1',
        name: 'Basic',
        permissions: ['Permissions.Users.View'],
      },
      isFetching: false,
    })
  })

  it('creates the role and opens it', async () => {
    // Arrange
    await renderForm()
    await nameRole()

    // Act
    await create()

    // Assert
    expect(mockUpsertRole).toHaveBeenCalledWith({
      name: 'Readers',
      description: undefined,
    })
    expect(mockUpdatePermissions).not.toHaveBeenCalled()
    expect(onFormCreate).toHaveBeenCalledWith('r-9')
  })

  it("copies the chosen role's permissions to the new role", async () => {
    // Arrange
    await renderForm()
    await nameRole()
    await copyFromBasic()

    // Act
    await create()

    // Assert
    expect(mockUpdatePermissions).toHaveBeenCalledWith({
      roleId: 'r-9',
      permissions: ['Permissions.Users.View'],
    })
    expect(mockSuccess).toHaveBeenCalledWith('Successfully created Role.')
    expect(onFormCreate).toHaveBeenCalledWith('r-9')
  })

  it('opens the new role, saying so, when copying its permissions fails', async () => {
    // Arrange — the role exists, so a second submit would create another.
    mockUpdatePermissions.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({ status: 400, detail: 'Choose another default role.' }),
        ),
    })
    await renderForm()
    await nameRole()
    await copyFromBasic()

    // Act
    await create()

    // Assert
    expect(mockWarning).toHaveBeenCalledWith(
      'Created the role, but its permissions were not copied. Choose another default role.',
    )
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormCreate).toHaveBeenCalledWith('r-9')
  })

  it("holds Create until the copied role's permissions arrive", async () => {
    // Arrange
    mockRoleToCopy.mockReturnValue({
      currentData: undefined,
      isFetching: true,
    })
    await renderForm()
    await nameRole()

    // Act
    await copyFromBasic()

    // Assert
    expect(screen.getByRole('button', { name: 'Create' })).toBeDisabled()
  })

  it('copies nothing from a role whose permissions failed to load', async () => {
    // Arrange — data still holds the role chosen before; currentData does not.
    const refetch = vi.fn()
    mockRoleToCopy.mockReturnValue({
      data: { id: 'r-0', name: 'Earlier', permissions: ['Permissions.All'] },
      currentData: undefined,
      isFetching: false,
      isError: true,
      refetch,
    })
    await renderForm()
    await nameRole()
    await copyFromBasic()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the permissions to copy.'),
    ).toBeInTheDocument()
    expect(refetch).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('button', { name: 'Create' })).toBeDisabled()
  })

  it('marks the name a 422 names and stays open', async () => {
    // Arrange
    mockUpsertRole.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['Readers already exists.'] },
          }),
        ),
    })
    await renderForm()
    await nameRole()

    // Act
    await create()

    // Assert
    expect(
      await screen.findByText('Readers already exists.'),
    ).toBeInTheDocument()
    expect(onFormCreate).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while creating the role.'),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    mockUpsertRole.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()
    await nameRole()

    // Act
    await create()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormCreate).not.toHaveBeenCalled()
  })
})
