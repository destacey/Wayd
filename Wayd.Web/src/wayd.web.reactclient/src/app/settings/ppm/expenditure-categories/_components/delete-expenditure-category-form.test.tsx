import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import DeleteExpenditureCategoryForm, {
  type DeleteExpenditureCategoryFormProps,
} from './delete-expenditure-category-form'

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
  import('@/src/store/features/ppm/expenditure-categories-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteExpenditureCategoryMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/ppm/expenditure-categories-api').useDeleteExpenditureCategoryMutation,
  }),
)

const category = {
  id: 7,
  name: 'Capital',
} as unknown as DeleteExpenditureCategoryFormProps['expenditureCategory']

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/ppm/expenditure-categories/7',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteExpenditureCategoryForm
      expenditureCategory={category}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteExpenditureCategoryForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the category and completes', async () => {
    // Arrange
    mockDelete.mockResolvedValue({ data: null })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith(7)
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully deleted expenditure category.',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'A category used by a project cannot be deleted.'),
      'A category used by a project cannot be deleted.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the expenditure category.',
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
