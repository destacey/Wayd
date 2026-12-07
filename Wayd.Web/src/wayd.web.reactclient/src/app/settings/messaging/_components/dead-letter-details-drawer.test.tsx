import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import DeadLetterDetailsDrawer from './dead-letter-details-drawer'

const mockRefetch = vi.fn()
let mockDeadLetter: {
  data?: object
  error?: unknown
  isLoading: boolean
  isFetching: boolean
}

// Every permission held.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The message load the test sets.
vi.mock(
  import('@/src/store/features/admin/messaging-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetDeadLetterByIdQuery: () => ({
        ...mockDeadLetter,
        refetch: mockRefetch,
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/messaging-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/messaging-api')
    >),
  }),
)

// The replay and discard actions are tested with their hook.
vi.mock(import('./use-dead-letter-actions'), async (importOriginal) => ({
  ...(await importOriginal()),
  default: () => ({ handleReplay: vi.fn(), handleDiscard: vi.fn() }),
}))

const renderDrawer = () =>
  render(
    <DeadLetterDetailsDrawer
      deadLetterId="m-1"
      drawerOpen
      onDrawerClose={vi.fn()}
    />,
  )

const FAILED = 'Failed to load the dead letter message.'

describe('DeadLetterDetailsDrawer', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockDeadLetter = {
      data: {
        id: 'm-1',
        messageType: 'Wayd.Events.PersonSyncedEvent, Wayd.Events',
      },
      isLoading: false,
      isFetching: false,
    }
  })

  it('shows the message', () => {
    // Arrange / Act
    renderDrawer()

    // Assert
    expect(screen.getByText('PersonSyncedEvent')).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })

  it('says a message that no longer exists was not found', () => {
    // Arrange
    mockDeadLetter = {
      error: refused({ status: 404 }),
      isLoading: false,
      isFetching: false,
    }

    // Act
    renderDrawer()

    // Assert
    expect(screen.getByText('Message not found')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('offers Retry when the message fails to load', async () => {
    // Arrange
    mockDeadLetter = {
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }
    renderDrawer()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText(FAILED)).toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })

  it('keeps Retry up, spinning, while it runs', () => {
    // Arrange — how RTK reports a refetch after a failure
    mockDeadLetter = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    renderDrawer()

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })
})
