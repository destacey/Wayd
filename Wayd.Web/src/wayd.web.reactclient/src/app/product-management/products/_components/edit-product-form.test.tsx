import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ConfigProvider } from 'antd'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { ProductDto } from '@/src/services/api/wayd.schemas'
import EditProductForm from './edit-product-form'

const product = {
  id: 'product-1',
  key: 7,
  name: 'Dispatch API',
  description: 'The dispatch surface.',
  externalId: 'acme/dispatch-api',
  tags: [],
} as unknown as ProductDto

const updateProduct = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

// The editor needs a browser layout jsdom lacks.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  MarkdownEditor: (() => (
    <textarea data-testid="markdown-editor" />
  )) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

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

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(
  import('@/src/store/features/product-management/products-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useUpdateProductMutation: (() => [
      updateProduct,
    ]) as unknown as typeof import('@/src/store/features/product-management/products-api').useUpdateProductMutation,
  }),
)

const renderForm = async () => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <EditProductForm
        product={product}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  return { onFormComplete }
}

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('EditProductForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    updateProduct.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('does not ask for the external link', async () => {
    // Linking a product to its repository is a different intent from renaming
    // it, and has its own action.
    // Arrange / Act
    await renderForm()

    // Assert
    expect(screen.queryByText('External Id')).not.toBeInTheDocument()
  })

  it('does not send the external link at all', async () => {
    // The link has its own endpoint. Sending it from here would put it back
    // under whole-record PUT semantics, where a rename clears it.
    // Arrange
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(updateProduct.mock.calls[0][0].request).not.toHaveProperty(
      'externalId',
    )
    expect(mockSuccess).toHaveBeenCalledWith('Product updated successfully.')
  })

  it('disables the name field when antd disables its components', async () => {
    // antd reaches a field through a React context, which only a component
    // imported from `antd` itself reads.
    // Arrange / Act
    await act(async () => {
      render(
        <ConfigProvider componentDisabled>
          <EditProductForm
            product={product}
            onFormComplete={() => {}}
            onFormCancel={() => {}}
          />
        </ConfigProvider>,
      )
    })

    // Assert
    expect(screen.getByRole('textbox', { name: 'Name' })).toBeDisabled()
  })

  it('marks the name when the API refuses it', async () => {
    // Arrange
    updateProduct.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['Another product already has this name.'] },
          }),
        ),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    expect(
      await screen.findByText('Another product already has this name.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the product. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange
    updateProduct.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
