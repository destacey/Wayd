import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import OrganizationTypeForm from './organization-type-form'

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

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockCreate = vi.fn()
const mockUpdate = vi.fn()
vi.mock(
  import('@/src/store/features/organizations/business-organizations-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateBusinessOrganizationTypeMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/organizations/business-organizations-api').useCreateBusinessOrganizationTypeMutation,
    useUpdateBusinessOrganizationTypeMutation: (() => [
      mockUpdate,
    ]) as unknown as typeof import('@/src/store/features/organizations/business-organizations-api').useUpdateBusinessOrganizationTypeMutation,
  }),
)

/** A mutation result whose `unwrap` resolves to what the server returned. */
const resolves = (data: unknown) => ({ unwrap: () => Promise.resolve(data) })

/** A mutation result whose `unwrap` rejects with what the server refused. */
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const renderForm = async (
  organizationType?: Parameters<
    typeof OrganizationTypeForm
  >[0]['organizationType'],
) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <OrganizationTypeForm
        organizationType={organizationType}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
  })
  return { onFormComplete }
}

/** Opens the add form with a name typed, ready to submit. */
const renderNamedForm = async () => {
  const result = await renderForm()
  await userEvent.type(screen.getByRole('textbox', { name: /Name/ }), 'Flow')
  return result
}

const clickAdd = () =>
  userEvent.click(screen.getByRole('button', { name: 'Add' }))

describe('OrganizationTypeForm', () => {
  beforeEach(() => {
    for (const mock of [mockSuccess, mockError, mockCreate, mockUpdate])
      mock.mockReset()
    mockCreate.mockReturnValue(resolves('cat-2'))
    mockUpdate.mockReturnValue(resolves(null))
  })

  it('adds a type with its name trimmed and a blank description left out', async () => {
    // Arrange
    const { onFormComplete } = await renderForm()
    await userEvent.type(
      screen.getByRole('textbox', { name: /Name/ }),
      ' Flow ',
    )
    await userEvent.type(
      screen.getByRole('textbox', { name: 'Description' }),
      '   ',
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockCreate).toHaveBeenCalledWith({
      name: 'Flow',
      description: undefined,
    })
    expect(mockSuccess).toHaveBeenCalledWith('Type added.')
  })

  it('renames a type by its id', async () => {
    // Arrange
    const { onFormComplete } = await renderForm({
      id: 'cat-1',
      name: 'Flow',
      description: 'How work moves.',
      order: 0,
      isActive: true,
      organizationCount: 3,
    })
    const name = screen.getByRole('textbox', { name: /Name/ })
    await userEvent.clear(name)
    await userEvent.type(name, 'Delivery flow')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockCreate).not.toHaveBeenCalled()
    expect(mockUpdate).toHaveBeenCalledWith({
      id: 'cat-1',
      request: { name: 'Delivery flow', description: 'How work moves.' },
    })
  })

  it('stays open and says so when another type already has the name', async () => {
    // Arrange
    mockCreate.mockReturnValue(
      rejects(
        refused({
          status: 400,
          detail: 'Another organization type already has this name.',
        }),
      ),
    )
    const { onFormComplete } = await renderNamedForm()

    // Act
    await clickAdd()

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith(
        'Another organization type already has this name.',
      ),
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An error occurred while adding the type. Please try again.'),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange
    mockCreate.mockReturnValue(rejects(error))
    const { onFormComplete } = await renderNamedForm()

    // Act
    await clickAdd()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
