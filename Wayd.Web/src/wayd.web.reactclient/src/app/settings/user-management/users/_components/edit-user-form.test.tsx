import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { UserDetailsDto } from '@/src/services/api/wayd.schemas'
import EditUserForm from './edit-user-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()

// Only the permission check the hook makes and the signed-in user the form compares with.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({
      hasPermissionClaim: () => true,
      user: { username: 'admin@example.com' },
    }),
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

const mockUpdateUser = vi.fn()
// The update the form submits, and the users whose employee links it leaves out.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateUserMutation: () => [mockUpdateUser],
      useGetUsersQuery: () => ({ data: [] }),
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

// Active employees only: the user's linked employee has left.
vi.mock(
  import('@/src/store/features/organizations/employee-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetEmployeesQuery: () => ({
        data: [{ id: 'e-2', displayName: 'Grace Hopper', isActive: true }],
        isLoading: false,
      }),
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

const user = {
  id: 'u-7',
  userName: 'ada@example.com',
  firstName: 'Ada',
  lastName: 'Lovelace',
  email: 'ada@example.com',
  isActive: true,
  loginProvider: 'Wayd',
  hasActiveIdentity: true,
  roles: [],
  employee: { id: 'e-1', key: 1, name: 'Ada Lovelace (former)' },
} as UserDetailsDto

const onFormUpdate = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <EditUserForm
        user={user}
        onFormUpdate={onFormUpdate}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const save = () => userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('EditUserForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUpdateUser.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('saves the user and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await save()

    // Assert
    expect(mockUpdateUser).toHaveBeenCalledWith(
      expect.objectContaining({ id: 'u-7', email: 'ada@example.com' }),
    )
    expect(mockSuccess).toHaveBeenCalledWith('Successfully updated user.')
    expect(onFormUpdate).toHaveBeenCalledTimes(1)
  })

  it('names a linked employee the employee list leaves out', async () => {
    // Act
    await renderForm()

    // Assert
    expect(screen.getByTitle('Ada Lovelace (former)')).toBeInTheDocument()
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    mockUpdateUser.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Email: ['Email is already taken.'] },
          }),
        ),
    })
    await renderForm()

    // Act
    await save()

    // Assert
    expect(
      await screen.findByText('Email is already taken.'),
    ).toBeInTheDocument()
    expect(onFormUpdate).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while updating the user.'),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    mockUpdateUser.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await save()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormUpdate).not.toHaveBeenCalled()
  })
})
