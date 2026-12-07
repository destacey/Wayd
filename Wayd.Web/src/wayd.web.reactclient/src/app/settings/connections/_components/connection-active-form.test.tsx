import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import ConnectionActiveForm from './connection-active-form'

const mockActivate = vi.fn()
const mockDeactivate = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission check the hook makes.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the dialog shows.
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

// Both mutations, each with a spy of its own.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useActivateConnectionMutation: () => [mockActivate],
      useDeactivateConnectionMutation: () => [mockDeactivate],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/app-integration/connections-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/app-integration/connections-api')
    >),
  }),
)

const onFormComplete = vi.fn()
const onFormCancel = vi.fn()

const renderForm = async (isActive: boolean) =>
  await act(async () =>
    render(
      <ConnectionActiveForm
        connectionId="c-4"
        connectionName="Acme Boards"
        isActive={isActive}
        onFormComplete={onFormComplete}
        onFormCancel={onFormCancel}
      />,
    ),
  )

describe('ConnectionActiveForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockActivate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    mockDeactivate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it.each([
    [
      true,
      'Deactivate',
      mockDeactivate,
      mockActivate,
      'Connection deactivated.',
    ],
    [false, 'Activate', mockActivate, mockDeactivate, 'Connection activated.'],
  ])(
    'when active is %s, %s changes the connection and closes',
    async (isActive, ok, called, notCalled, success) => {
      // Arrange
      await renderForm(isActive)

      // Act
      await userEvent.click(screen.getByRole('button', { name: ok }))

      // Assert
      expect(called).toHaveBeenCalledWith('c-4')
      expect(notCalled).not.toHaveBeenCalled()
      expect(mockSuccess).toHaveBeenCalledWith(success)
      expect(onFormComplete).toHaveBeenCalledTimes(1)
    },
  )

  it.each([
    ...failedSubmits('Failed to deactivate the connection.').map(
      (row) => [...row, true, 'Deactivate', mockDeactivate] as const,
    ),
    ...failedSubmits('Failed to activate the connection.').map(
      (row) => [...row, false, 'Activate', mockActivate] as const,
    ),
  ])(
    '%s once and stays open (active: %s)',
    async (_, error, toast, isActive, ok, mutation) => {
      // Arrange
      mutation.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm(isActive)

      // Act
      await userEvent.click(screen.getByRole('button', { name: ok }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
      expect(screen.getByRole('dialog')).toBeInTheDocument()
    },
  )

  it('closes without asking when Connections.Update is missing', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm(true)

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Connections.Update',
    )
    expect(onFormCancel).toHaveBeenCalledTimes(1)
    expect(mockDeactivate).not.toHaveBeenCalled()
  })
})
