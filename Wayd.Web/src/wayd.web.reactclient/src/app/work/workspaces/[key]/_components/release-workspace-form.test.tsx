import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ApiResponseError } from '@/src/services/api-response-error'
import ReleaseWorkspaceForm from './release-workspace-form'

const mockMessageSuccess = vi.fn()
const mockMessageError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockMessageSuccess, error: mockMessageError }),
}))

const mockHasPermissionClaim = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
}))

const mockRelease = vi.fn()
vi.mock('@/src/store/features/work-management/workspace-api', () => ({
  useReleaseWorkspaceMutation: () => [mockRelease],
}))

const refusal = (detail: string): ApiResponseError => ({
  kind: 'api-response',
  status: 400,
  url: '/api/work/workspaces/workspace-1/release',
  headers: {},
  detail,
})

const renderForm = async ({
  onFormSave = vi.fn(),
  onFormCancel = vi.fn(),
} = {}) =>
  act(async () =>
    render(
      <ReleaseWorkspaceForm
        workspaceId="workspace-1"
        workspaceKey="AGL"
        workspaceName="Agile"
        onFormSave={onFormSave}
        onFormCancel={onFormCancel}
      />,
    ),
  )

describe('ReleaseWorkspaceForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockRelease.mockResolvedValue({ data: null })
  })

  it('releases the workspace and confirms it', async () => {
    // Arrange
    const user = userEvent.setup()
    const onFormSave = vi.fn()
    await renderForm({ onFormSave })

    // Act
    await user.click(screen.getByRole('button', { name: 'Release' }))

    // Assert
    expect(mockRelease).toHaveBeenCalledWith('workspace-1')
    expect(mockMessageSuccess).toHaveBeenCalledWith('Released AGL to Wayd.')
    expect(onFormSave).toHaveBeenCalled()
  })

  it('shows why the release was refused and stays open', async () => {
    // Arrange
    const user = userEvent.setup()
    const onFormSave = vi.fn()
    const detail =
      'Workspace AGL is still synced by Contoso Boards. Delete that connection before releasing the workspace.'
    mockRelease.mockResolvedValue({ error: refusal(detail) })
    await renderForm({ onFormSave })

    // Act
    await user.click(screen.getByRole('button', { name: 'Release' }))

    // Assert
    expect(mockMessageError).toHaveBeenCalledWith(detail)
    expect(onFormSave).not.toHaveBeenCalled()
  })
})
