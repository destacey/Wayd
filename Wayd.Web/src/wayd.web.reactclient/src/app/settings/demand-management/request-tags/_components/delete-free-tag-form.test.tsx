import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import DeleteFreeTagForm from './delete-free-tag-form'

const mockError = vi.fn()
const mockHasPermissionClaim = vi.fn(() => true)

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: mockError,
    success: vi.fn(),
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: mockHasPermissionClaim,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteFreeIntakeRequestTagMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useDeleteFreeIntakeRequestTagMutation,
  }),
)

const mockDelete = vi.fn()
const tag = {
  id: 't-free',
  name: 'follow up',
  isFree: true,
  isActive: true,
  requestCount: 3,
}

const renderForm = async (onComplete = vi.fn()) =>
  await act(async () =>
    render(
      <DeleteFreeTagForm
        tag={tag}
        onFormComplete={onComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

describe('DeleteFreeTagForm', () => {
  beforeEach(() => {
    mockDelete.mockReset()
    mockError.mockReset()
    mockDelete.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('says the tag goes from every desk, counting only visible requests, then deletes it', async () => {
    // Arrange
    const onComplete = vi.fn()
    await renderForm(onComplete)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))

    // Assert
    expect(
      screen.getByText(/on every desk: 3 that you can see, and any on private/),
    ).toBeInTheDocument()
    expect(mockDelete).toHaveBeenCalledWith('t-free')
    expect(onComplete).toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while deleting the tag.'),
  )('stays open when the delete fails: %s', async (_, error, shown) => {
    // Arrange
    mockDelete.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const onComplete = vi.fn()
    await renderForm(onComplete)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onComplete).not.toHaveBeenCalled()
  })
})
