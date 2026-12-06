import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { ProductDto } from '@/src/services/api/wayd.schemas'
import ManageProductTeamsForm from './manage-product-teams-form'

const setTeams = vi.fn()
const messageError = vi.fn()
const onFormComplete = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: messageError,
    success: vi.fn(),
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
    useSetProductTeamsMutation: (() => [
      setTeams,
    ]) as unknown as typeof import('@/src/store/features/product-management/products-api').useSetProductTeamsMutation,
  }),
)

vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetTeamOptionsQuery: (() => ({
      data: [
        { label: 'Atlas', value: 'atlas' },
        { label: 'Payments', value: 'payments' },
      ],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/organizations/team-api').useGetTeamOptionsQuery,
  }),
)

// Payments is linked and active; Legacy Ops is linked but has since been deactivated.
const product = {
  id: 'web',
  key: 2,
  name: 'Storefront Web',
  teams: [
    { id: 'payments', key: 7, name: 'Payments', code: 'PAY', isActive: true },
    { id: 'legacy', key: 9, name: 'Legacy Ops', code: 'LEG', isActive: false },
  ],
} as unknown as ProductDto

const renderForm = async () => {
  await act(async () => {
    render(
      <ManageProductTeamsForm
        product={product}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
}

/** Removes Legacy Ops from the selection, the change every save below makes. */
const removeLegacy = async () => {
  const legacy = screen
    .getByText('Legacy Ops (inactive)')
    .closest('.ant-select-selection-item')!
  await act(async () => {
    fireEvent.click(legacy.querySelector('.ant-select-selection-item-remove')!)
  })
}

/** Picks Atlas, linked to nothing yet, from the team list. */
const addAtlas = async () => {
  await act(async () => {
    fireEvent.mouseDown(screen.getByRole('combobox'))
  })
  const atlas = await screen.findByTitle('Atlas')
  await act(async () => {
    fireEvent.click(atlas)
  })
}

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

beforeEach(() => {
  vi.clearAllMocks()
  setTeams.mockReturnValue({ unwrap: () => Promise.resolve(undefined) })
})

describe('ManageProductTeamsForm', () => {
  it("starts with the product's current teams selected, an inactive one by name, and nothing to save", async () => {
    // Arrange / Act
    await renderForm()

    // Assert
    expect(screen.getByText('Payments')).toBeInTheDocument()
    expect(screen.getByText('Legacy Ops (inactive)')).toBeInTheDocument()
    expect(screen.getByText('No changes')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('says what will change once a team is removed, and allows saving', async () => {
    // Arrange
    await renderForm()

    // Act
    await removeLegacy()

    // Assert
    expect(
      await screen.findByText('0 to link, 1 to unlink'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })

  it('saves the whole set the form holds, adding and removing in one change', async () => {
    // Arrange
    await renderForm()
    await removeLegacy()
    await addAtlas()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(setTeams).toHaveBeenCalledWith({
      productId: 'web',
      teamIds: ['payments', 'atlas'],
    })
  })

  it('marks the teams when the API refuses them', async () => {
    // Arrange
    setTeams.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { TeamIds: ['A team can be listed only once.'] },
          }),
        ),
    })
    await renderForm()
    await removeLegacy()

    // Act
    await clickSave()

    // Assert
    expect(
      await screen.findByText('A team can be listed only once.'),
    ).toBeInTheDocument()
    expect(messageError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the teams. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange
    setTeams.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()
    await removeLegacy()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(messageError).toHaveBeenCalledWith(shown))
    expect(messageError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
