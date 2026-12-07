import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ConnectionDetailsDto } from '@/src/services/api/wayd.schemas'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import DeleteConnectionForm from './delete-connection-form'

const mockDelete = vi.fn()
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

// The delete, so its result can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useDeleteConnectionMutation: () => [mockDelete],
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

const connection = {
  id: 'c-9',
  name: 'Acme Boards',
  connector: { id: 0, name: 'Azure DevOps' },
} as unknown as ConnectionDetailsDto

const onFormSave = vi.fn()
const onFormCancel = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <DeleteConnectionForm
        connection={connection}
        onFormSave={onFormSave}
        onFormCancel={onFormCancel}
      />,
    ),
  )

describe('DeleteConnectionForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockDelete.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('deletes the connection and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))

    // Assert
    expect(mockDelete).toHaveBeenCalledWith('c-9')
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully deleted Azure DevOps connection.',
    )
    expect(onFormSave).toHaveBeenCalledTimes(1)
  })

  it.each(
    failedSubmits(
      'An unexpected error occurred while deleting the Azure DevOps connection.',
    ),
  )('%s once and stays open', async (_, error, toast) => {
    // Arrange
    mockDelete.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormSave).not.toHaveBeenCalled()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('closes without asking when Connections.Delete is missing', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Connections.Delete',
    )
    expect(onFormCancel).toHaveBeenCalledTimes(1)
    expect(mockDelete).not.toHaveBeenCalled()
  })
})
