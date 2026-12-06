import { act, render, screen, waitFor } from '@testing-library/react'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import userEvent from '@testing-library/user-event'
import ManageRoleUsersForm, {
  ManageRoleUsersFormProps,
} from './manage-role-users-form'

const mockMessageSuccess = vi.fn()
const mockMessageError = vi.fn()
// Only the toasts the form shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({
        success: mockMessageSuccess,
        error: mockMessageError,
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

const mockHasPermissionClaim = vi.fn()
// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

const mockManageRoleUsers = vi.fn()
const mockUseGetUsersQuery = vi.fn()
const mockUseManageRoleUsersMutation = vi.fn()
// Every user, and the change the dialog submits.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetUsersQuery: (...args: unknown[]) => mockUseGetUsersQuery(...args),
      useManageRoleUsersMutation: () => mockUseManageRoleUsersMutation(),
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

const mockUseGetRoleUsersQuery = vi.fn()
// The role's members as loaded.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetRoleUsersQuery: (...args: unknown[]) =>
        mockUseGetRoleUsersQuery(...args),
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

// Test data
const allUsers = [
  {
    id: 'user-1',
    userName: 'jdoe',
    firstName: 'Jane',
    lastName: 'Doe',
    email: 'jane.doe@test.com',
    isActive: true,
    roles: [{ id: 'role-2', name: 'User' }],
  },
  {
    id: 'user-2',
    userName: 'jsmith',
    firstName: 'John',
    lastName: 'Smith',
    email: 'john.smith@test.com',
    isActive: true,
    roles: [
      { id: 'role-2', name: 'User' },
      { id: 'role-3', name: 'Viewer' },
    ],
  },
  {
    id: 'user-3',
    userName: 'bwilson',
    firstName: 'Bob',
    lastName: 'Wilson',
    email: 'bob.wilson@test.com',
    isActive: false,
    roles: [{ id: 'role-2', name: 'User' }],
  },
]

const roleUsers = [
  {
    id: 'user-1',
    userName: 'jdoe',
    firstName: 'Jane',
    lastName: 'Doe',
    email: 'jane.doe@test.com',
    isActive: true,
    roles: [{ id: 'role-1', name: 'Admin' }],
  },
]

const defaultProps: ManageRoleUsersFormProps = {
  roleId: 'role-1',
  roleName: 'Admin',
  onFormComplete: vi.fn(),
  onFormCancel: vi.fn(),
}

describe('ManageRoleUsersForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockManageRoleUsers.mockReturnValue({
      unwrap: () => Promise.resolve(null),
    })
    mockUseManageRoleUsersMutation.mockReturnValue([mockManageRoleUsers])
    mockUseGetUsersQuery.mockReturnValue({
      data: allUsers,
      isLoading: false,
      error: undefined,
    })
    mockUseGetRoleUsersQuery.mockReturnValue({
      data: roleUsers,
      isLoading: false,
      error: undefined,
    })
  })

  it('renders the dialog for the role, with both lists and a save button', async () => {
    // Arrange / Act
    render(<ManageRoleUsersForm {...defaultProps} />)

    // Assert
    await waitFor(() => {
      expect(screen.getByText('Manage Role Users')).toBeInTheDocument()
      expect(screen.getByText('Admin')).toBeInTheDocument()
      expect(screen.getByText('Available Users')).toBeInTheDocument()
      expect(screen.getByText('Users with Role')).toBeInTheDocument()
      expect(
        screen.getByRole('button', { name: 'Save Changes' }),
      ).toBeInTheDocument()
    })
  })

  it('disables Save Changes button when there are no changes', async () => {
    // Arrange / Act
    render(<ManageRoleUsersForm {...defaultProps} />)

    // Assert
    await waitFor(() => {
      const saveButton = screen.getByRole('button', { name: 'Save Changes' })
      expect(saveButton).toBeDisabled()
    })
  })

  it('does not show pending changes section initially', async () => {
    // Arrange / Act
    render(<ManageRoleUsersForm {...defaultProps} />)

    // Assert
    await waitFor(() => {
      expect(screen.queryByText('Pending Changes')).not.toBeInTheDocument()
    })
  })

  it('renders inactive users with (Inactive) suffix', async () => {
    // Arrange / Act
    render(<ManageRoleUsersForm {...defaultProps} />)

    // Assert
    await waitFor(() => {
      expect(screen.getByText(/Bob Wilson \(Inactive\)/)).toBeInTheDocument()
    })
  })

  it('renders user emails in transfer list', async () => {
    // Arrange / Act
    render(<ManageRoleUsersForm {...defaultProps} />)

    // Assert
    await waitFor(() => {
      expect(screen.getByText('jane.doe@test.com')).toBeInTheDocument()
      expect(screen.getByText('john.smith@test.com')).toBeInTheDocument()
      expect(screen.getByText('bob.wilson@test.com')).toBeInTheDocument()
    })
  })

  it('renders user roles as comma-separated list in transfer list', async () => {
    // Arrange / Act
    render(<ManageRoleUsersForm {...defaultProps} />)

    // Assert
    await waitFor(() => {
      expect(screen.getByText('User, Viewer')).toBeInTheDocument()
      const userRoles = screen.getAllByText('User')
      expect(userRoles.length).toBeGreaterThan(0)
    })
  })

  it('calls onFormCancel and shows error when user lacks permission', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)
    const onFormCancel = vi.fn()

    // Act
    render(
      <ManageRoleUsersForm {...defaultProps} onFormCancel={onFormCancel} />,
    )

    // Assert
    await waitFor(() => {
      expect(mockMessageError).toHaveBeenCalledWith(
        'You do not have permission to perform this action.',
      )
      expect(onFormCancel).toHaveBeenCalled()
    })
  })

  it('does not open modal when user lacks permission', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    render(<ManageRoleUsersForm {...defaultProps} />)

    // Assert
    await waitFor(() => {
      expect(screen.queryByText('Manage Role Users')).not.toBeInTheDocument()
    })
  })

  it('calls onFormCancel and shows error when all users query fails', async () => {
    // Arrange
    mockUseGetUsersQuery.mockReturnValue({
      data: undefined,
      isLoading: false,
      error: { status: 500 },
    })
    const onFormCancel = vi.fn()

    // Act
    render(
      <ManageRoleUsersForm {...defaultProps} onFormCancel={onFormCancel} />,
    )

    // Assert
    await waitFor(() => {
      expect(mockMessageError).toHaveBeenCalledWith('Failed to load users.')
      expect(onFormCancel).toHaveBeenCalled()
    })
  })

  it('calls onFormCancel and shows error when role users query fails', async () => {
    // Arrange
    mockUseGetRoleUsersQuery.mockReturnValue({
      data: undefined,
      isLoading: false,
      error: { status: 500 },
    })
    const onFormCancel = vi.fn()

    // Act
    render(
      <ManageRoleUsersForm {...defaultProps} onFormCancel={onFormCancel} />,
    )

    // Assert
    await waitFor(() => {
      expect(mockMessageError).toHaveBeenCalledWith('Failed to load users.')
      expect(onFormCancel).toHaveBeenCalled()
    })
  })

  it('calls onFormCancel when cancel button is clicked', async () => {
    // Arrange
    const user = userEvent.setup()
    const onFormCancel = vi.fn()
    render(
      <ManageRoleUsersForm {...defaultProps} onFormCancel={onFormCancel} />,
    )
    await waitFor(() => {
      expect(screen.getByText('Manage Role Users')).toBeInTheDocument()
    })

    // Act
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    // Assert
    expect(onFormCancel).toHaveBeenCalled()
  })

  it('passes roleId to useGetRoleUsersQuery', () => {
    // Arrange / Act
    render(<ManageRoleUsersForm {...defaultProps} roleId="role-42" />)

    // Assert
    expect(mockUseGetRoleUsersQuery).toHaveBeenCalledWith('role-42')
  })

  describe('saving', () => {
    /** Moves John Smith into the role and saves. */
    const addJohnAndSave = async () => {
      await act(async () => render(<ManageRoleUsersForm {...defaultProps} />))
      await userEvent.click(screen.getByText('John Smith'))
      await userEvent.click(screen.getByRole('button', { name: 'right' }))
      await userEvent.click(
        screen.getByRole('button', { name: 'Save Changes' }),
      )
    }

    it('adds the users moved into the role and closes', async () => {
      // Act
      await addJohnAndSave()

      // Assert
      expect(mockManageRoleUsers).toHaveBeenCalledWith({
        roleId: 'role-1',
        userIdsToAdd: ['user-2'],
        userIdsToRemove: [],
      })
      expect(mockMessageSuccess).toHaveBeenCalledWith(
        'Successfully updated role users.',
      )
      expect(defaultProps.onFormComplete).toHaveBeenCalledTimes(1)
    })

    it.each([
      [
        "a 422 shows the dialog's message",
        refused({ status: 422, errors: { UserIdsToAdd: ['Unknown user.'] } }),
        'An error occurred while updating role users. Please try again.',
      ],
      ...failedSubmits(
        'An error occurred while updating role users. Please try again.',
      ),
    ])('%s and stays open', async (_, error, toast) => {
      // Arrange
      mockManageRoleUsers.mockReturnValue({
        unwrap: () => Promise.reject(error),
      })

      // Act
      await addJohnAndSave()

      // Assert
      expect(mockMessageError).toHaveBeenCalledTimes(1)
      expect(mockMessageError).toHaveBeenCalledWith(toast)
      expect(defaultProps.onFormComplete).not.toHaveBeenCalled()
    })

    it("holds Save Changes while the role's members reload", async () => {
      // Arrange — the changes are worked out against the members as loaded.
      mockUseGetRoleUsersQuery.mockReturnValue({
        data: roleUsers,
        isLoading: false,
        isFetching: true,
        error: undefined,
      })
      await act(async () => render(<ManageRoleUsersForm {...defaultProps} />))

      // Act
      await userEvent.click(screen.getByText('John Smith'))
      await userEvent.click(screen.getByRole('button', { name: 'right' }))

      // Assert
      expect(
        screen.getByRole('button', { name: 'Save Changes' }),
      ).toBeDisabled()
    })
  })
})
