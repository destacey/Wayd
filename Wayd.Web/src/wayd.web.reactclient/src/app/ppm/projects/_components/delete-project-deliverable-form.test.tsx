import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import DeleteProjectDeliverableForm, {
  type DeleteProjectDeliverableFormProps,
} from './delete-project-deliverable-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const mockDelete = vi.fn()
vi.mock(
  import('@/src/store/features/ppm/project-deliverables-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteProjectDeliverableMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/ppm/project-deliverables-api').useDeleteProjectDeliverableMutation,
  }),
)

const deliverable = {
  id: 'd-1',
  name: 'Launch checklist',
} as unknown as DeleteProjectDeliverableFormProps['deliverable']

const failed = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/ppm/projects/p-1/deliverables/d-1',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteProjectDeliverableForm
      projectId="p-1"
      projectRevision={4}
      deliverable={deliverable}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteProjectDeliverableForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the deliverable at the revision shown and completes', async () => {
    // Arrange
    mockDelete.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith({
      projectId: 'p-1',
      deliverableId: 'd-1',
      expectedRevision: 4,
    })
    expect(mockSuccess).toHaveBeenCalledWith('Deliverable deleted.')
  })

  it.each([
    [
      'a 409 says to reload',
      failed(409, 'Revision mismatch.'),
      'The project changed since you opened it. Reload it and try again.',
    ],
    [
      'a 404 says the deliverable is gone',
      failed(404, 'Not found.'),
      'This deliverable no longer exists. Reload the project.',
    ],
    [
      'a 400 shows its detail',
      failed(400, 'A started deliverable cannot be deleted.'),
      'A started deliverable cannot be deleted.',
    ],
    [
      "a 500 shows the form's message",
      failed(500, 'DbUpdateException'),
      'Failed to delete the deliverable.',
    ],
  ])('%s', async (_, error, shown) => {
    // Arrange
    mockDelete.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
