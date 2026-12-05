import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import DeleteProjectLifecycleForm, {
  type DeleteProjectLifecycleFormProps,
} from './delete-project-lifecycle-form'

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
  import('@/src/store/features/ppm/project-lifecycles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteProjectLifecycleMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/ppm/project-lifecycles-api').useDeleteProjectLifecycleMutation,
  }),
)

const lifecycle = {
  id: 'lc-1',
  key: 3,
  name: 'Waterfall',
} as unknown as DeleteProjectLifecycleFormProps['lifecycle']

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/ppm/project-lifecycles/lc-1',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteProjectLifecycleForm
      lifecycle={lifecycle}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteProjectLifecycleForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the lifecycle and completes', async () => {
    // Arrange
    mockDelete.mockResolvedValue({ data: null })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith('lc-1')
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully deleted project lifecycle.',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'A lifecycle used by a project cannot be deleted.'),
      'A lifecycle used by a project cannot be deleted.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the project lifecycle.',
    ],
  ])('%s', async (_, error, shown) => {
    // Arrange
    mockDelete.mockResolvedValue({ error })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
