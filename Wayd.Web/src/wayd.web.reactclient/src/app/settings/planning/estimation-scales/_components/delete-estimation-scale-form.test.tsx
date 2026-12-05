import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import DeleteEstimationScaleForm from './delete-estimation-scale-form'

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
  import('@/src/store/features/planning/estimation-scales-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteEstimationScaleMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/planning/estimation-scales-api').useDeleteEstimationScaleMutation,
  }),
)

const scale = {
  id: '0b6f8c1e-5d7a-4f0e-9c3b-2a1d4e6f8a90',
  key: 7,
  name: 'Fibonacci',
}

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: `/api/planning/estimation-scales/${scale.id}`,
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteEstimationScaleForm
      estimationScale={scale}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteEstimationScaleForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockDelete.mockResolvedValue({ data: null })
  })

  it('names the scale by its key, never its id', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(screen.getByText('7 - Fibonacci')).toBeInTheDocument()
    expect(screen.queryByText(new RegExp(scale.id))).not.toBeInTheDocument()
  })

  it('deletes the scale by its id', async () => {
    // Arrange
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith(scale.id)
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully deleted estimation scale.',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'A scale used by a poker session cannot be deleted.'),
      'A scale used by a poker session cannot be deleted.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the estimation scale.',
    ],
  ])('stays open when the delete fails: %s', async (_, error, shown) => {
    // Arrange
    mockDelete.mockResolvedValue({ error })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
