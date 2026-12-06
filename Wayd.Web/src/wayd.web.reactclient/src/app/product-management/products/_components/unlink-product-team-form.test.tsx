import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import { ProductTeamLinkDto } from '@/src/services/api/wayd.schemas'
import UnlinkProductTeamForm from './unlink-product-team-form'

const mutate = vi.fn()
const messageError = vi.fn()
const messageSuccess = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: messageError,
    success: messageSuccess,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(
  import('@/src/store/features/product-management/products-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useUnlinkProductTeamMutation: (() => [
      mutate,
    ]) as unknown as typeof import('@/src/store/features/product-management/products-api').useUnlinkProductTeamMutation,
  }),
)

// A rolled-up row: the link is on Checkout, beneath the product page it was read from.
const link = {
  product: { id: 'checkout', key: 5, name: 'Checkout' },
  productPath: [{ id: 'web', key: 2, name: 'Storefront Web' }],
  team: { id: 'payments', key: 7, name: 'Payments', code: 'PAY' },
} as unknown as ProductTeamLinkDto

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <UnlinkProductTeamForm
      link={link}
      onFormComplete={onFormComplete}
      onFormCancel={() => {}}
    />,
  )
  return { onFormComplete }
}

const clickUnlink = () =>
  userEvent.click(screen.getByRole('button', { name: 'Unlink' }))

beforeEach(() => {
  vi.clearAllMocks()
  mutate.mockReturnValue({ unwrap: () => Promise.resolve(undefined) })
})

describe('UnlinkProductTeamForm', () => {
  it('unlinks the team from the product the link is on, not the page it was read from', async () => {
    // Arrange
    const { onFormComplete } = renderForm()

    // Act
    await clickUnlink()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mutate).toHaveBeenCalledWith({
      productId: 'checkout',
      teamId: 'payments',
    })
  })

  it.each(
    failedSubmits(
      'An error occurred while unlinking the team. Please try again.',
    ),
  )('stays open when the unlink fails: %s', async (_, error, shown) => {
    // Arrange
    mutate.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = renderForm()

    // Act
    await clickUnlink()

    // Assert
    await waitFor(() => expect(messageError).toHaveBeenCalledWith(shown))
    expect(messageSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
