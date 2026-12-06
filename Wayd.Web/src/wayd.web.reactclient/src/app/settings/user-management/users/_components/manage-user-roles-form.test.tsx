import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import ManageUserRolesForm from './manage-user-roles-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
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

const mockManage = vi.fn()
const mockRolesQuery = vi.fn()
// The change the dialog submits and the roles it loads.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useManageUserRolesMutation: () => [mockManage],
      useGetUserRolesQuery: () => mockRolesQuery(),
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

const roles = [
  { roleId: 'r-1', roleName: 'Admin', enabled: false },
  { roleId: 'r-2', roleName: 'Basic', enabled: true },
]

const onFormComplete = vi.fn()
const onFormCancel = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <ManageUserRolesForm
        userId="u-7"
        onFormComplete={onFormComplete}
        onFormCancel={onFormCancel}
      />,
    ),
  )

const save = () => userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('ManageUserRolesForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockManage.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    mockRolesQuery.mockReturnValue({
      data: roles,
      isFetching: false,
      error: undefined,
    })
  })

  it("saves the user's assigned roles and closes", async () => {
    // Arrange
    await renderForm()

    // Act
    await save()

    // Assert
    expect(mockManage).toHaveBeenCalledWith({
      userId: 'u-7',
      roleNames: ['Basic'],
    })
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('holds Save while the roles reload', async () => {
    // Arrange — saving sends the whole list, so not one seeded from a stale copy.
    mockRolesQuery.mockReturnValue({
      data: roles,
      isFetching: true,
      error: undefined,
    })

    // Act
    await renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('closes when the roles fail to load, even with an earlier copy', async () => {
    // Arrange
    mockRolesQuery.mockReturnValue({
      data: roles,
      isFetching: false,
      error: new TypeError('Failed to fetch'),
    })

    // Act
    await renderForm()

    // Assert
    await waitFor(() => expect(onFormCancel).toHaveBeenCalledTimes(1))
    expect(mockError).toHaveBeenCalledWith('Failed to load user roles.')
  })

  it.each(
    failedSubmits(
      'An error occurred while updating user roles. Please try again.',
    ),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    mockManage.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await save()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('does not open without UserRoles.Update', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.UserRoles.Update',
    )
    expect(
      screen.queryByRole('button', { name: 'Save' }),
    ).not.toBeInTheDocument()
    mockHasPermissionClaim.mockReturnValue(true)
  })
})
