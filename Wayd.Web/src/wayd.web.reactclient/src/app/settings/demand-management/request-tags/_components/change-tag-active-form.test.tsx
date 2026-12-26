import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import ChangeTagActiveForm from './change-tag-active-form'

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
    useSetIntakeRequestTagActiveMutation: (() => [
      mockSetActive,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useSetIntakeRequestTagActiveMutation,
  }),
)

const mockSetActive = vi.fn()
const tag = { id: 't-1', name: 'Payments', isActive: true, requestCount: 4 }

describe('ChangeTagActiveForm', () => {
  beforeEach(() => {
    mockSetActive.mockReset()
    mockError.mockReset()
    mockSetActive.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('deactivates the tag, saying the requests carrying it keep it', async () => {
    // Arrange
    const onComplete = vi.fn()
    await act(async () =>
      render(
        <ChangeTagActiveForm
          categoryId="category-1"
          tag={tag}
          isActive={false}
          onFormComplete={onComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Deactivate' }))

    // Assert
    expect(
      screen.getByText(
        /4 request\(s\) you can see carry this tag. Every request/,
      ),
    ).toBeInTheDocument()
    expect(mockSetActive).toHaveBeenCalledWith({
      categoryId: 'category-1',
      tagId: 't-1',
      isActive: false,
    })
    expect(onComplete).toHaveBeenCalled()
  })

  it('activates an inactive tag', async () => {
    // Arrange
    await act(async () =>
      render(
        <ChangeTagActiveForm
          categoryId="category-1"
          tag={{ ...tag, isActive: false }}
          isActive
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Activate' }))

    // Assert
    expect(mockSetActive).toHaveBeenCalledWith({
      categoryId: 'category-1',
      tagId: 't-1',
      isActive: true,
    })
  })

  it('asks for the permission the API requires', async () => {
    // Arrange / Act
    await act(async () =>
      render(
        <ChangeTagActiveForm
          categoryId="category-1"
          tag={tag}
          isActive={false}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.DemandManagement.Manage',
    )
  })

  it.each(
    failedSubmits('An unexpected error occurred while deactivating the tag.'),
  )('stays open when the change fails: %s', async (_, error, shown) => {
    // Arrange
    mockSetActive.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const onComplete = vi.fn()
    await act(async () =>
      render(
        <ChangeTagActiveForm
          categoryId="category-1"
          tag={tag}
          isActive={false}
          onFormComplete={onComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Deactivate' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onComplete).not.toHaveBeenCalled()
  })
})
