import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { ProductDto } from '@/src/services/api/wayd.schemas'
import ManageTeamProductsForm, { toTreeData } from './manage-team-products-form'
import { buildProductTree } from '../../_components'

const setTeamProducts = vi.fn()
const messageError = vi.fn()

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: messageError, success: vi.fn() }),
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const product = (id: string, name: string, parentId?: string) =>
  ({
    id,
    key: id.length,
    name,
    parent: parentId ? { id: parentId, key: 1, name: parentId } : undefined,
    teams: [],
    tags: [],
  }) as unknown as ProductDto

// Storefront contains Web and Checkout; Identity Service stands alone.
const PRODUCTS = [
  product('storefront', 'Storefront'),
  product('web', 'Storefront Web', 'storefront'),
  product('checkout', 'Checkout', 'storefront'),
  product('identity', 'Identity Service'),
]

vi.mock('@/src/store/features/product-management/products-api', () => ({
  useGetProductsQuery: () => ({ data: PRODUCTS, isLoading: false }),
  useSetTeamProductsMutation: () => [setTeamProducts],
}))

const onFormComplete = vi.fn()

const renderForm = (currentProductIds: string[]) =>
  render(
    <ManageTeamProductsForm
      teamId="payments"
      teamName="Payments"
      currentProductIds={currentProductIds}
      onFormComplete={onFormComplete}
      onFormCancel={() => {}}
    />,
  )

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

/** The checkbox on a product's tree node. */
const checkboxOf = (name: string) =>
  screen
    .getByTitle(name)
    .closest('.ant-tree-treenode')!
    .querySelector('.ant-tree-checkbox') as HTMLElement

const isChecked = (name: string) =>
  checkboxOf(name).classList.contains('ant-tree-checkbox-checked')

beforeEach(() => {
  vi.clearAllMocks()
  setTeamProducts.mockReturnValue({ unwrap: () => Promise.resolve(undefined) })
})

describe('ManageTeamProductsForm', () => {
  it("starts with the team's current products checked, and nothing to save", () => {
    // Arrange / Act
    renderForm(['checkout'])

    // Assert
    expect(isChecked('Checkout')).toBe(true)
    expect(isChecked('Storefront')).toBe(false)
    expect(screen.getByText('No changes')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('checks a parent without checking its children, since a link is on one product', () => {
    // Arrange
    renderForm([])

    // Act
    fireEvent.click(checkboxOf('Storefront'))

    // Assert
    expect(isChecked('Storefront')).toBe(true)
    expect(isChecked('Storefront Web')).toBe(false)
    expect(screen.getByText('1 to link, 0 to unlink')).toBeInTheDocument()
  })

  it('saves the whole set: the products kept and added, without the ones unchecked', async () => {
    // Arrange
    renderForm(['checkout', 'identity'])
    fireEvent.click(checkboxOf('Identity Service'))
    fireEvent.click(checkboxOf('Storefront Web'))

    // Act
    await clickSave()

    // Assert
    expect(screen.getByText('1 to link, 1 to unlink')).toBeInTheDocument()
    expect(setTeamProducts).toHaveBeenCalledWith({
      teamId: 'payments',
      productIds: ['checkout', 'web'],
    })
  })

  it('keeps a checked product the search has hidden', async () => {
    // Arrange
    renderForm(['identity'])

    // Act — search down to Checkout and check it while Identity Service is out of view
    fireEvent.change(screen.getByLabelText('Search products'), {
      target: { value: 'check' },
    })
    fireEvent.click(checkboxOf('Checkout'))
    await clickSave()

    // Assert
    expect(screen.queryByTitle('Identity Service')).not.toBeInTheDocument()
    expect(setTeamProducts).toHaveBeenCalledWith({
      teamId: 'payments',
      productIds: ['identity', 'checkout'],
    })
  })

  const fallback =
    'An error occurred while updating the products. Please try again.'

  it.each(failedSubmits(fallback))(
    'stays open when the save fails: %s',
    async (_, error, shown) => {
      // Arrange
      setTeamProducts.mockReturnValue({ unwrap: () => Promise.reject(error) })
      renderForm([])
      fireEvent.click(checkboxOf('Checkout'))

      // Act
      await clickSave()

      // Assert
      await waitFor(() => expect(messageError).toHaveBeenCalledWith(shown))
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it("shows a 422's messages, since no field holds the products", async () => {
    // Arrange
    setTeamProducts.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { ProductIds: ['A product can be listed only once.'] },
          }),
        ),
    })
    renderForm([])
    fireEvent.click(checkboxOf('Checkout'))

    // Act
    await clickSave()

    // Assert
    await waitFor(() =>
      expect(messageError).toHaveBeenCalledWith(
        'A product can be listed only once.',
      ),
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})

describe('toTreeData', () => {
  it('keeps the ancestors of a match, so it is shown where it sits', () => {
    // Act
    const data = toTreeData(buildProductTree(PRODUCTS), 'web')

    // Assert
    expect(data).toEqual([
      {
        key: 'storefront',
        title: 'Storefront',
        children: [{ key: 'web', title: 'Storefront Web', children: [] }],
      },
    ])
  })

  it('orders each level by name', () => {
    // Act
    const data = toTreeData(buildProductTree(PRODUCTS), '')

    // Assert
    expect(data.map((n) => n.title)).toEqual(['Identity Service', 'Storefront'])
    expect(data[1].children!.map((n) => n.title)).toEqual([
      'Checkout',
      'Storefront Web',
    ])
  })
})
