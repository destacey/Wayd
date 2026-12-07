import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { StatusWorkflowDetailsDto } from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import ArchiveStatusWorkflowForm from './archive-status-workflow-form'

const mockArchive = vi.fn()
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

// The archive, so its result can be chosen.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useArchiveStatusWorkflowMutation: () => [mockArchive],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/status-workflows-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/status-workflows-api')
    >),
  }),
)

const statusWorkflow = {
  id: 'w-1',
  key: 7,
  name: 'Version Lifecycle',
  isAssigned: false,
} satisfies Partial<StatusWorkflowDetailsDto> as StatusWorkflowDetailsDto

const onFormComplete = vi.fn()
const onFormCancel = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <ArchiveStatusWorkflowForm
        statusWorkflow={statusWorkflow}
        onFormComplete={onFormComplete}
        onFormCancel={onFormCancel}
      />,
    ),
  )

describe('ArchiveStatusWorkflowForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockArchive.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('archives the workflow and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Archive' }))

    // Assert
    expect(mockArchive).toHaveBeenCalledWith('w-1')
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
  })

  it.each([
    ...failedSubmits(
      'An unexpected error occurred while archiving the status workflow.',
    ),
    // A confirm has no fields to mark, so it shows the messages themselves.
    [
      'a 422 shows its messages',
      refused({ status: 422, errors: { Id: ['The workflow is in use.'] } }),
      'The workflow is in use.',
    ],
  ])('%s once and stays open', async (_, error, toast) => {
    // Arrange
    mockArchive.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Archive' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('closes without asking when StatusWorkflows.Delete is missing', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.StatusWorkflows.Delete',
    )
    expect(onFormCancel).toHaveBeenCalledTimes(1)
    expect(mockArchive).not.toHaveBeenCalled()
  })
})
