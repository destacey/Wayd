import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import { ProductDto } from '@/src/services/api/wayd.schemas'
import DeleteProductForm from './delete-product-form'

const mockDelete = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: mockError,
    success: mockSuccess,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: mockHasPermissionClaim,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(
  import('@/src/store/features/product-management/products-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteProductMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/product-management/products-api').useDeleteProductMutation,
  }),
)

const product = {
  id: '11111111-1111-1111-1111-111111111111',
  key: 7,
  name: 'Dispatch API',
} as ProductDto

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteProductForm
      product={product}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const clickDelete = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteProductForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockDelete.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('deletes the product by its id', async () => {
    // Arrange
    const { onFormComplete } = renderForm()

    // Act
    await clickDelete()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockDelete).toHaveBeenCalledWith(product.id)
    expect(mockSuccess).toHaveBeenCalledWith('Product deleted successfully.')
  })

  it('asks for the permission the API requires', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Products.Delete',
    )
  })

  it.each(
    failedSubmits(
      'An error occurred while deleting the product. Please try again.',
    ),
  )('stays open when the delete fails: %s', async (_, error, shown) => {
    // Arrange
    mockDelete.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = renderForm()

    // Act
    await clickDelete()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
