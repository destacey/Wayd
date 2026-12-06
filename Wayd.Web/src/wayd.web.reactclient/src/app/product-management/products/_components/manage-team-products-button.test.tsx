import { fireEvent, render, screen } from '@testing-library/react'
import ManageTeamProductsButton from './manage-team-products-button'

let mockCanUpdate = true
let mockTeamProducts: {
  data: unknown[] | undefined
  error?: unknown
  isLoading: boolean
  isFetching?: boolean
  isError?: boolean
}
const manageForm = vi.fn()

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: () => mockCanUpdate }),
}))

vi.mock('@/src/store/features/product-management/products-api', () => ({
  useGetTeamProductsQuery: () => mockTeamProducts,
}))

// The dialog is tested on its own; here only what the button hands it matters.
vi.mock('./manage-team-products-form', () => ({
  default: (props: unknown) => {
    manageForm(props)
    return <div>Manage dialog</div>
  },
}))

beforeEach(() => {
  vi.clearAllMocks()
  mockCanUpdate = true
  mockTeamProducts = {
    data: [
      { product: { id: 'checkout' }, team: { id: 'payments' } },
      { product: { id: 'web' }, team: { id: 'payments' } },
    ],
    isLoading: false,
  }
})

describe('ManageTeamProductsButton', () => {
  it("opens Manage Products with the team's current products", () => {
    // Arrange
    render(<ManageTeamProductsButton teamId="payments" teamName="Payments" />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Manage Products' }))

    // Assert
    expect(screen.getByText('Manage dialog')).toBeInTheDocument()
    expect(manageForm).toHaveBeenCalledWith(
      expect.objectContaining({
        teamId: 'payments',
        teamName: 'Payments',
        currentProductIds: ['checkout', 'web'],
      }),
    )
  })

  it.each([
    ['while they load', { data: undefined, isLoading: true }],
    [
      'when they fail to load',
      {
        data: undefined,
        error: new TypeError('Failed to fetch'),
        isLoading: false,
        isError: true,
      },
    ],
    [
      'while they reload',
      {
        data: [{ product: { id: 'checkout' }, team: { id: 'payments' } }],
        isLoading: false,
        isFetching: true,
      },
    ],
    [
      'when a reload fails, leaving the list from before it',
      {
        data: [{ product: { id: 'checkout' }, team: { id: 'payments' } }],
        error: new TypeError('Failed to fetch'),
        isLoading: false,
        isError: true,
      },
    ],
  ])(
    "offers Manage Products only once the team's products are known: %s",
    (_, query) => {
      // Arrange — saving from an empty list would unlink every product.
      mockTeamProducts = query

      // Act
      render(<ManageTeamProductsButton teamId="payments" teamName="Payments" />)

      // Assert
      expect(
        screen.getByRole('button', { name: 'Manage Products' }),
      ).toBeDisabled()
    },
  )

  it('renders nothing without permission to update products', () => {
    // Arrange
    mockCanUpdate = false

    // Act
    const { container } = render(
      <ManageTeamProductsButton teamId="payments" teamName="Payments" />,
    )

    // Assert
    expect(container).toBeEmptyDOMElement()
  })
})
