import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import type {
  ActiveElevationDto,
  ElevationArea,
  ElevationAreaDto,
} from '@/src/services/api/wayd.schemas'
import { asInstant } from '@/src/utils/instant'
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

const mockOpenElevationFor = vi.fn()
let mockIsKnown = true
let mockAvailableAreas: ElevationAreaDto[] = []
let mockActive: ActiveElevationDto | null = null

// The areas the user may elevate and those that are on, which the test sets.
vi.mock(
  import('@/src/components/contexts/elevation'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    default: () => ({
      isKnown: mockIsKnown,
      availableAreas: mockAvailableAreas,
      active: mockActive,
      openElevation: vi.fn(),
      openElevationFor: mockOpenElevationFor,
      pageKey: 0,
      reloadPage: vi.fn(),
    }),
  }),
)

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

const demandManagement: ElevationAreaDto = {
  code: 'DemandManagement',
  name: 'Demand Management',
  permission: 'Permissions.IntakeRequests.Administer',
}

const turnedOn = (...areas: ElevationArea[]): ActiveElevationDto => ({
  areas,
  reason: 'Clean up',
  startedAt: asInstant('2026-12-26T09:00:00Z'),
  endsAt: asInstant('2026-12-26T10:00:00Z'),
})

const hiddenMessage = {
  id: 'm-1',
  messageType: 'IntakeRequestCreatedEventV2',
  hiddenArea: 'DemandManagement',
}

const FAILED = 'Failed to load the dead letter message.'

describe('DeadLetterDetailsDrawer', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockIsKnown = true
    mockAvailableAreas = []
    mockActive = null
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
    expect(screen.getByText('Exception Message')).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })

  it('offers admin access to the area of a message that is hidden', async () => {
    // Arrange
    mockAvailableAreas = [demandManagement]
    mockDeadLetter.data = hiddenMessage
    renderDrawer()

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Turn On Admin Access' }),
    )

    // Assert
    expect(
      screen.getByText(/Turn on admin access for Demand Management/),
    ).toBeInTheDocument()
    expect(screen.queryByText('Exception Message')).not.toBeInTheDocument()
    expect(mockOpenElevationFor).toHaveBeenCalledWith('DemandManagement')
  })

  it('offers to add the area while another is on', async () => {
    // Arrange
    mockAvailableAreas = [demandManagement]
    mockActive = turnedOn('Roadmaps')
    mockDeadLetter.data = hiddenMessage
    renderDrawer()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add Area' }))

    // Assert
    expect(mockOpenElevationFor).toHaveBeenCalledWith('DemandManagement')
  })

  it('offers Reload while the message is still the one loaded before access came on', async () => {
    // Arrange
    mockAvailableAreas = [demandManagement]
    mockActive = turnedOn('DemandManagement')
    mockDeadLetter.data = hiddenMessage
    renderDrawer()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Reload' }))

    // Assert
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(
      screen.queryByRole('button', { name: 'Turn On Admin Access' }),
    ).not.toBeInTheDocument()
  })

  it('does not say what the roles include before that is known', () => {
    // Arrange
    mockIsKnown = false
    mockDeadLetter.data = hiddenMessage

    // Act
    renderDrawer()

    // Assert
    expect(
      screen.getByText('They can name a private record.'),
    ).toBeInTheDocument()
  })

  it('offers nothing to someone who cannot turn on access to the area', () => {
    // Arrange
    mockDeadLetter.data = hiddenMessage

    // Act
    renderDrawer()

    // Assert
    expect(
      screen.getByText(/your roles do not include admin access/),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Turn On Admin Access' }),
    ).not.toBeInTheDocument()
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
