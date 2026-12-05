import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import DeletePortfolioForm, {
  type DeletePortfolioFormProps,
} from './delete-portfolio-form'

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
  import('@/src/store/features/ppm/portfolios-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeletePortfolioMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/ppm/portfolios-api').useDeletePortfolioMutation,
  }),
)

const portfolio = {
  id: 'pf-1',
  key: 3,
  name: 'Growth',
} as unknown as DeletePortfolioFormProps['portfolio']

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/ppm/portfolios/pf-1',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeletePortfolioForm
      portfolio={portfolio}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeletePortfolioForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the portfolio and completes', async () => {
    // Arrange
    mockDelete.mockResolvedValue({ data: null })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith({
      portfolioId: 'pf-1',
      cacheKey: 3,
    })
    expect(mockSuccess).toHaveBeenCalledWith('Successfully deleted Portfolio.')
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'A portfolio with programs cannot be deleted.'),
      'A portfolio with programs cannot be deleted.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the portfolio.',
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
