import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import UserAccountActionForm, {
  type UserAccountAction,
} from './user-account-action-form'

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

const mockRuns = {
  unlock: vi.fn(),
  activate: vi.fn(),
  deactivate: vi.fn(),
  'cancel-tenant-migration': vi.fn(),
  'cancel-provider-migration': vi.fn(),
}
// Each action's mutation, with a spy of its own.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUnlockUserMutation: () => [mockRuns.unlock],
      useActivateUserMutation: () => [mockRuns.activate],
      useDeactivateUserMutation: () => [mockRuns.deactivate],
      useCancelTenantMigrationMutation: () => [
        mockRuns['cancel-tenant-migration'],
      ],
      useCancelProviderMigrationMutation: () => [
        mockRuns['cancel-provider-migration'],
      ],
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

const onFormComplete = vi.fn()

const renderForm = async (action: UserAccountAction) =>
  await act(async () =>
    render(
      <UserAccountActionForm
        action={action}
        userId="u-7"
        userName="Ada Lovelace"
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

describe('UserAccountActionForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    for (const run of Object.values(mockRuns)) {
      run.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    }
  })

  it.each([
    ['unlock', 'Unlock', 'Account unlocked successfully.'],
    ['activate', 'Activate', 'Account activated successfully.'],
    ['deactivate', 'Deactivate', 'Account deactivated successfully.'],
    [
      'cancel-tenant-migration',
      'Cancel Migration',
      'Pending migration canceled.',
    ],
    [
      'cancel-provider-migration',
      'Cancel Migration',
      'Pending provider migration canceled.',
    ],
  ] as const)('%s changes the user and closes', async (action, ok, success) => {
    // Arrange
    await renderForm(action)

    // Act
    await userEvent.click(screen.getByRole('button', { name: ok }))

    // Assert
    expect(mockRuns[action]).toHaveBeenCalledWith('u-7')
    for (const [other, run] of Object.entries(mockRuns)) {
      if (other !== action) expect(run).not.toHaveBeenCalled()
    }
    expect(mockSuccess).toHaveBeenCalledWith(success)
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it.each(failedSubmits('Failed to deactivate the account.'))(
    '%s and stays open',
    async (_, error, toast) => {
      // Arrange
      mockRuns.deactivate.mockReturnValue({
        unwrap: () => Promise.reject(error),
      })
      await renderForm('deactivate')

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Deactivate' }))

      // Assert
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it('does not open without Users.Update', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm('deactivate')

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Users.Update',
    )
    expect(
      screen.queryByRole('button', { name: 'Deactivate' }),
    ).not.toBeInTheDocument()
    mockHasPermissionClaim.mockReturnValue(true)
  })
})
