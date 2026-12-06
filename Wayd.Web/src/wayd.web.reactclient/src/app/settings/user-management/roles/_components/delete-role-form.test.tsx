import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import DeleteRoleForm from './delete-role-form'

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

const mockDeleteRole = vi.fn()
const mockUserCount = vi.fn()
// The delete the dialog makes, and how many users hold the role.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useDeleteRoleMutation: () => [mockDeleteRole],
      useGetRoleUsersCountQuery: () => ({ data: mockUserCount() }),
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

const onFormComplete = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <DeleteRoleForm
        role={{ id: 'r-3', name: 'Readers' }}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteRoleForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUserCount.mockReturnValue(0)
    mockDeleteRole.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('deletes the role and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await confirm()

    // Assert
    expect(mockDeleteRole).toHaveBeenCalledWith('r-3')
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('shows no user count for a role nobody holds', async () => {
    // Arrange / Act
    await renderForm()

    // Assert
    expect(screen.getByRole('dialog')).not.toHaveTextContent(/0/)
  })

  it('offers no delete for a role users hold', async () => {
    // Arrange
    mockUserCount.mockReturnValue(2)

    // Act
    await renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Delete' })).toBeDisabled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while deleting the role.'),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    mockDeleteRole.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await confirm()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('does not open without Roles.Manage', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Roles.Manage',
    )
    expect(
      screen.queryByRole('button', { name: 'Delete' }),
    ).not.toBeInTheDocument()
    mockHasPermissionClaim.mockReturnValue(true)
  })
})
