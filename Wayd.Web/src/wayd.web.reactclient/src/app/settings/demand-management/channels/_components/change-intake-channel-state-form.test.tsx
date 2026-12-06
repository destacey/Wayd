import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import ChangeIntakeChannelStateForm from './change-intake-channel-state-form'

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
    useArchiveIntakeChannelMutation: (() => [
      mockArchive,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useArchiveIntakeChannelMutation,
    useRestoreIntakeChannelMutation: (() => [
      mockRestore,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useRestoreIntakeChannelMutation,
  }),
)

const mockArchive = vi.fn()
const mockRestore = vi.fn()
const channel = { id: 'c-1', name: 'Support', order: 1, isActive: true }

describe('ChangeIntakeChannelStateForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockArchive.mockReset()
    mockRestore.mockReset()
    mockArchive.mockReturnValue({ unwrap: () => Promise.resolve() })
    mockRestore.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('archives the channel, saying requests keep it', async () => {
    // Arrange
    const onComplete = vi.fn()
    await act(async () =>
      render(
        <ChangeIntakeChannelStateForm
          channel={channel}
          archive
          onFormComplete={onComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Archive' }))

    // Assert
    expect(
      screen.getByText(/Requests already from this channel keep it/),
    ).toBeInTheDocument()
    expect(mockArchive).toHaveBeenCalledWith('c-1')
    expect(mockRestore).not.toHaveBeenCalled()
    expect(onComplete).toHaveBeenCalled()
  })

  it('restores an archived channel', async () => {
    // Arrange
    await act(async () =>
      render(
        <ChangeIntakeChannelStateForm
          channel={{ ...channel, isActive: false }}
          archive={false}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Restore' }))

    // Assert
    expect(mockRestore).toHaveBeenCalledWith('c-1')
    expect(mockArchive).not.toHaveBeenCalled()
  })

  it('asks for the permission the API requires', async () => {
    // Arrange / Act
    await act(async () =>
      render(
        <ChangeIntakeChannelStateForm
          channel={channel}
          archive
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.IntakeRequests.Administer',
    )
  })

  it.each(
    failedSubmits('An unexpected error occurred while archiving the channel.'),
  )('stays open when the archive fails: %s', async (_, error, shown) => {
    // Arrange
    mockArchive.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const onComplete = vi.fn()
    await act(async () =>
      render(
        <ChangeIntakeChannelStateForm
          channel={channel}
          archive
          onFormComplete={onComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Archive' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onComplete).not.toHaveBeenCalled()
  })
})
