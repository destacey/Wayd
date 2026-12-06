import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import CreateTagCategoryForm from './create-tag-category-form'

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

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateIntakeRequestTagCategoryMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useCreateIntakeRequestTagCategoryMutation,
  }),
)

const mockCreate = vi.fn()
const renderForm = async (onComplete = vi.fn()) => {
  await act(async () =>
    render(
      <CreateTagCategoryForm
        onFormComplete={onComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )
  return onComplete
}

describe('CreateTagCategoryForm', () => {
  beforeEach(() => {
    mockCreate.mockReset()
    mockError.mockReset()
    mockCreate.mockReturnValue({ unwrap: () => Promise.resolve('category-9') })
  })

  it('adds a single-tag category by default', async () => {
    // Arrange
    const onComplete = await renderForm()
    await userEvent.type(screen.getByLabelText('Name'), 'Area')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockCreate).toHaveBeenCalledWith({
      name: 'Area',
      description: undefined,
      allowsMany: false,
    })
    expect(onComplete).toHaveBeenCalled()
  })

  it('adds a category that allows many tags when switched on', async () => {
    // Arrange
    await renderForm()
    await userEvent.type(screen.getByLabelText('Name'), 'Customer segment')
    await userEvent.click(screen.getByRole('switch'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockCreate).toHaveBeenCalledWith(
      expect.objectContaining({ name: 'Customer segment', allowsMany: true }),
    )
  })

  it('marks the name when the API refuses it', async () => {
    // Arrange
    mockCreate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['Name must be 64 characters or fewer.'] },
          }),
        ),
    })
    const onComplete = await renderForm()
    await userEvent.type(screen.getByLabelText('Name'), 'Area')

    // Act
    await act(() =>
      userEvent.click(screen.getByRole('button', { name: 'Add' })),
    )

    // Assert
    expect(
      await screen.findByText('Name must be 64 characters or fewer.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while adding the tag category. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange
    mockCreate.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const onComplete = await renderForm()
    await userEvent.type(screen.getByLabelText('Name'), 'Area')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onComplete).not.toHaveBeenCalled()
  })
})
