import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import IntakeChannelForm from './intake-channel-form'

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
    useCreateIntakeChannelMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useCreateIntakeChannelMutation,
    useUpdateIntakeChannelMutation: (() => [
      mockUpdate,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useUpdateIntakeChannelMutation,
  }),
)

const mockCreate = vi.fn()
const mockUpdate = vi.fn()
const channel = {
  id: 'c-1',
  name: 'Support',
  description: 'Raised from support cases.',
  order: 3,
  isActive: true,
}

describe('IntakeChannelForm', () => {
  beforeEach(() => {
    mockCreate.mockReset()
    mockUpdate.mockReset()
    mockError.mockReset()
  })

  it('adds a channel, sending no description when none is given', async () => {
    // Arrange
    mockCreate.mockReturnValue({ unwrap: () => Promise.resolve('c-9') })
    const onComplete = vi.fn()
    await act(async () =>
      render(
        <IntakeChannelForm
          onFormComplete={onComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )
    await userEvent.type(screen.getByLabelText('Name'), 'Partner')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockCreate).toHaveBeenCalledWith({
      name: 'Partner',
      description: undefined,
    })
    expect(onComplete).toHaveBeenCalled()
  })

  it('opens on the channel being edited and saves its changes', async () => {
    // Arrange
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() })
    await act(async () =>
      render(
        <IntakeChannelForm
          channel={channel}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )
    const name = screen.getByLabelText('Name')
    expect(name).toHaveValue('Support')
    await userEvent.clear(name)
    await userEvent.type(name, 'Customer support')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith({
      id: 'c-1',
      name: 'Customer support',
      description: 'Raised from support cases.',
    })
  })

  const renderEdit = async () => {
    const onComplete = vi.fn()
    await act(async () =>
      render(
        <IntakeChannelForm
          channel={channel}
          onFormComplete={onComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )
    return onComplete
  }

  it('asks for the permission the API requires', async () => {
    // Arrange / Act
    await renderEdit()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.IntakeRequests.Administer',
    )
  })

  it('marks the name when the API refuses it', async () => {
    // Arrange
    mockUpdate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['A channel with this name already exists.'] },
          }),
        ),
    })
    const onComplete = await renderEdit()

    // Act
    await act(() =>
      userEvent.click(screen.getByRole('button', { name: 'Save' })),
    )

    // Assert
    expect(
      await screen.findByText('A channel with this name already exists.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the channel. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange
    mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const onComplete = await renderEdit()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onComplete).not.toHaveBeenCalled()
  })
})
