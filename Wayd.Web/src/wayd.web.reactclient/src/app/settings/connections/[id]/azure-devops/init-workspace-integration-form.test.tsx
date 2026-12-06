import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import InitWorkspaceIntegrationForm from './init-workspace-integration-form'

const mockInit = vi.fn()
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

// The setup, so its result can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/azdo-integration-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useInitAzdoConnectionWorkspaceMutation: () => [mockInit],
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

const onFormSave = vi.fn()
const onFormCancel = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <InitWorkspaceIntegrationForm
        connectionId="connection-1"
        externalId="project-mobile"
        workspaceName="Mobile"
        onFormSave={onFormSave}
        onFormCancel={onFormCancel}
      />,
    ),
  )

const setUp = () =>
  userEvent.click(screen.getByRole('button', { name: 'Set Up' }))

describe('InitWorkspaceIntegrationForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockInit.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('sets up the project and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await setUp()

    // Assert
    expect(mockInit).toHaveBeenCalledWith({
      id: 'connection-1',
      externalId: 'project-mobile',
      workspaceKey: 'MOBILE',
      workspaceName: 'Mobile',
    })
    expect(onFormSave).toHaveBeenCalledTimes(1)
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    mockInit.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { WorkspaceKey: ['The key is reserved.'] },
          }),
        ),
    })
    await renderForm()

    // Act
    await setUp()

    // Assert
    expect(await screen.findByText('The key is reserved.')).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormSave).not.toHaveBeenCalled()
  })

  it.each(failedSubmits('Failed to set up Mobile.'))(
    '%s once and stays open',
    async (_, error, toast) => {
      // Arrange
      mockInit.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm()

      // Act
      await setUp()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormSave).not.toHaveBeenCalled()
      expect(screen.getByLabelText('Workspace Key')).toHaveValue('MOBILE')
    },
  )

  it('closes without asking when Connections.Update is missing', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Connections.Update',
    )
    expect(onFormCancel).toHaveBeenCalledTimes(1)
  })
})
