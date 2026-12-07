import { act, fireEvent, render, screen } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import { NotificationDto } from '@/src/services/api/wayd.schemas'
import { NoNotificationsMessage } from '@/src/components/common/notifications/notification-list'
import {
  buildNotification,
  buildNotifiedRecord,
} from '@/src/components/common/notifications/notification-test-data'
import NotificationsPage from './page'

vi.mock('@/src/components/hoc', () => ({
  requireFeatureFlag: (Page: React.ComponentType) => Page,
}))

const mockUseAuth = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => mockUseAuth(),
}))

const mockUseList = vi.fn()
const mockUseCount = vi.fn()
const mockMarkAllRead = vi.fn()
vi.mock('@/src/store/features/common/notifications-api', () => ({
  useGetMyNotificationsInfiniteQuery: (...args: unknown[]) =>
    mockUseList(...args),
  useGetUnreadNotificationCountQuery: (...args: unknown[]) =>
    mockUseCount(...args),
  useMarkAllNotificationsReadMutation: () => [
    mockMarkAllRead,
    { isLoading: false },
  ],
  useMarkRecordNotificationsReadMutation: () => [vi.fn(), {}],
}))

vi.mock('@/src/store/features/common/notification-mutes-api', () => ({
  useMuteRecordMutation: () => [vi.fn(), {}],
  useUnmuteRecordMutation: () => [vi.fn(), {}],
}))

const mockMessageError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({
    success: vi.fn(),
    error: mockMessageError,
    destroy: vi.fn(),
  }),
}))

vi.mock('./_components/muted-notifications', () => ({
  default: () => <div>Everything you muted</div>,
}))

const notification = (id: string, name: string): NotificationDto =>
  buildNotification({ record: buildNotifiedRecord({ id, key: id, name }) })

const list = (pages: NotificationDto[][], hasNextPage = false) => ({
  data: { pages: pages.map((items) => ({ items })) },
  isLoading: false,
  isError: false,
  hasNextPage,
  isFetchingNextPage: false,
  fetchNextPage: vi.fn(),
})

describe('NotificationsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUseAuth.mockReturnValue({ user: { employeeId: 'emp-1' } })
    mockUseCount.mockReturnValue({ data: { count: 1, isCapped: false } })
  })

  it('shows every loaded page, refetched on each visit', () => {
    // Arrange
    mockUseList.mockReturnValue(
      list([[notification('1', 'Apollo')], [notification('2', 'Gemini')]]),
    )

    // Act
    render(<NotificationsPage />)

    // Assert
    expect(mockUseList).toHaveBeenCalledWith(
      { unreadOnly: undefined, pageSize: 25 },
      { refetchOnMountOrArgChange: true },
    )
    expect(screen.getAllByRole('listitem')).toHaveLength(2)
  })

  it('loads the next page on request', () => {
    // Arrange
    const result = list([[notification('1', 'Apollo')]], true)
    mockUseList.mockReturnValue(result)
    render(<NotificationsPage />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Load more' }))

    // Assert
    expect(result.fetchNextPage).toHaveBeenCalledTimes(1)
  })

  it('offers no more when the last page is loaded', () => {
    // Arrange
    mockUseList.mockReturnValue(list([[notification('1', 'Apollo')]]))

    // Act
    render(<NotificationsPage />)

    // Assert
    expect(screen.queryByRole('button', { name: 'Load more' })).toBeNull()
  })

  it('marks everything read', async () => {
    // Arrange
    mockUseList.mockReturnValue(list([[notification('1', 'Apollo')]]))
    mockMarkAllRead.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    render(<NotificationsPage />)

    // Act
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Mark all read' }))
    })

    // Assert
    expect(mockMarkAllRead).toHaveBeenCalledTimes(1)
    expect(mockMessageError).not.toHaveBeenCalled()
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'Nothing to mark.' }),
      'Nothing to mark.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Could not mark your notifications read.',
    ],
  ])('says why marking all read failed: %s', async (_, error, shown) => {
    // Arrange
    mockUseList.mockReturnValue(list([[notification('1', 'Apollo')]]))
    mockMarkAllRead.mockReturnValue({ unwrap: () => Promise.reject(error) })
    render(<NotificationsPage />)

    // Act
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Mark all read' }))
    })

    // Assert
    expect(mockMessageError).toHaveBeenCalledTimes(1)
    expect(mockMessageError).toHaveBeenCalledWith(shown)
  })

  it('offers no mark all read when nothing is unread', () => {
    // Arrange
    mockUseList.mockReturnValue(list([[notification('1', 'Apollo')]]))
    mockUseCount.mockReturnValue({ data: { count: 0, isCapped: false } })

    // Act
    render(<NotificationsPage />)

    // Assert
    expect(screen.getByRole('button', { name: 'Mark all read' })).toBeDisabled()
  })

  it('explains following when nothing has arrived', () => {
    // Arrange
    mockUseList.mockReturnValue(list([[]]))

    // Act
    render(<NotificationsPage />)

    // Assert
    expect(screen.getByText(NoNotificationsMessage)).toBeInTheDocument()
  })

  it('shows everything muted on the Muted tab', () => {
    // Arrange
    mockUseList.mockReturnValue(list([[notification('1', 'Apollo')]]))
    render(<NotificationsPage />)
    expect(screen.queryByText('Everything you muted')).toBeNull()

    // Act
    fireEvent.click(screen.getByRole('tab', { name: 'Muted' }))

    // Assert
    expect(screen.getByText('Everything you muted')).toBeInTheDocument()
  })

  it('offers Retry when the list fails to load, and keeps it up while it runs', () => {
    // Arrange
    const refetch = vi.fn()
    const failed = {
      data: undefined,
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
      refetch,
    }
    mockUseList.mockReturnValue(failed)
    mockUseCount.mockReturnValue({ data: { count: 0, isCapped: false } })
    const { rerender } = render(<NotificationsPage />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    mockUseList.mockReturnValue({
      ...failed,
      isLoading: true,
      isFetching: true,
    })
    rerender(<NotificationsPage />)

    // Assert
    expect(refetch).toHaveBeenCalledTimes(1)
    expect(
      screen.getByText('Could not load your notifications.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('asks for a linked employee, and loads nothing, without one', () => {
    // Arrange
    mockUseAuth.mockReturnValue({ user: { employeeId: undefined } })

    // Act
    render(<NotificationsPage />)

    // Assert
    expect(
      screen.getByText(/Notifications need your account to be linked/),
    ).toBeInTheDocument()
    expect(mockUseList).not.toHaveBeenCalled()
  })
})
