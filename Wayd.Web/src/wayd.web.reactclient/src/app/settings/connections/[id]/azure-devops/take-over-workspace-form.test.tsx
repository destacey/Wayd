import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { AzureDevOpsExistingWorkspaceDto } from '@/src/services/api/wayd.schemas'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import TakeOverWorkspaceForm from './take-over-workspace-form'

const mockMessageSuccess = vi.fn()
const mockMessageError = vi.fn()
// Only the toasts the dialog shows.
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
// Only the permission check the hook makes.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

const mockTakeOver = vi.fn()
const mockAdopt = vi.fn()
// Both mutations, each with a spy of its own.
vi.mock(
  import('@/src/store/features/app-integration/azdo-integration-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useTakeOverAzdoWorkspaceMutation: () => [mockTakeOver],
      useAdoptAzdoWorkspaceMutation: () => [mockAdopt],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/app-integration/azdo-integration-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/app-integration/azdo-integration-api')
    >),
  }),
)

const existing = (
  overrides: Partial<AzureDevOpsExistingWorkspaceDto> = {},
): AzureDevOpsExistingWorkspaceDto => ({
  workspaceExternalId: 'project-data',
  workspaceId: 'wayd-data',
  workspaceKey: 'DATA',
  workspaceName: 'Data Platform',
  ownership: 'Managed',
  heldBy: { id: 'connection-old', name: 'Old Connection', isDeleted: false },
  ...overrides,
})

const renderForm = async (
  workspace: AzureDevOpsExistingWorkspaceDto,
  { onFormSave = vi.fn(), onFormCancel = vi.fn() } = {},
) =>
  act(async () =>
    render(
      <TakeOverWorkspaceForm
        connectionId="connection-new"
        projectName="Data"
        existing={workspace}
        onFormSave={onFormSave}
        onFormCancel={onFormCancel}
      />,
    ),
  )

describe('TakeOverWorkspaceForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockTakeOver.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    mockAdopt.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('adopts a workspace released to Wayd instead of taking it over', async () => {
    // Arrange
    const user = userEvent.setup()
    const onFormSave = vi.fn()
    await renderForm(existing({ ownership: 'Owned', heldBy: undefined }), {
      onFormSave,
    })

    // Act
    await user.click(screen.getByRole('button', { name: 'Adopt' }))

    // Assert
    expect(screen.getByText('Adopt Data?')).toBeInTheDocument()
    expect(screen.getByText(/was released to Wayd/)).toBeInTheDocument()
    expect(mockAdopt).toHaveBeenCalledWith({
      connectionId: 'connection-new',
      workspaceExternalId: 'project-data',
    })
    expect(mockTakeOver).not.toHaveBeenCalled()
    expect(onFormSave).toHaveBeenCalled()
  })

  it('names the workspace and the live connection that stops syncing it', async () => {
    // Arrange / Act
    await renderForm(existing())

    // Assert
    expect(screen.getByText('DATA - Data Platform')).toBeInTheDocument()
    expect(screen.getByText('Old Connection')).toBeInTheDocument()
    expect(
      screen.getByText(
        /, which stops syncing it, and from any other connection that still lists it\./,
      ),
    ).toBeInTheDocument()
  })

  it('says when the previous connection was deleted', async () => {
    // Arrange / Act
    await renderForm(
      existing({
        heldBy: {
          id: 'connection-old',
          name: 'Old Connection',
          isDeleted: true,
        },
      }),
    )

    // Assert
    expect(
      screen.getByText(
        /\(a deleted connection\) and from any other connection that still lists it\./,
      ),
    ).toBeInTheDocument()
  })

  it('says when no connection holds the workspace', async () => {
    // Arrange / Act
    await renderForm(existing({ heldBy: null }))

    // Assert
    expect(
      screen.getByText('No other connection holds it now.'),
    ).toBeInTheDocument()
  })

  it('takes the project over and reports success', async () => {
    // Arrange
    const onFormSave = vi.fn()
    await renderForm(existing(), { onFormSave })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Take Over' }))

    // Assert
    expect(mockTakeOver).toHaveBeenCalledWith({
      connectionId: 'connection-new',
      workspaceExternalId: 'project-data',
    })
    expect(onFormSave).toHaveBeenCalled()
    expect(mockMessageSuccess).toHaveBeenCalledWith(
      'This connection now syncs Data into DATA.',
    )
  })

  it.each(
    failedSubmits('An unexpected error occurred while taking over Data.'),
  )('%s once and stays open', async (_, error, toast) => {
    // Arrange
    mockTakeOver.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const onFormSave = vi.fn()
    await renderForm(existing(), { onFormSave })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Take Over' }))

    // Assert
    expect(mockMessageError).toHaveBeenCalledWith(toast)
    expect(mockMessageError).toHaveBeenCalledTimes(1)
    expect(onFormSave).not.toHaveBeenCalled()
    expect(mockMessageSuccess).not.toHaveBeenCalled()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('closes without taking over for a user who cannot update connections', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)
    const onFormCancel = vi.fn()

    // Act
    await renderForm(existing(), { onFormCancel })

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Connections.Update',
    )
    expect(onFormCancel).toHaveBeenCalled()
    expect(
      screen.queryByRole('button', { name: 'Take Over' }),
    ).not.toBeInTheDocument()
    expect(mockTakeOver).not.toHaveBeenCalled()
  })
})
