import { configureStore } from '@reduxjs/toolkit'
import { refused } from '@/src/services/api-response-error-test-utils'
import { apiSlice } from '../apiSlice'
import {
  buildNotification,
  buildNotifiedRecord,
} from '@/src/components/common/notifications/notification-test-data'
import { notificationsApi } from './notifications-api'

const getNotifications = vi.fn()
const getUnreadCount = vi.fn()
const markRecordRead = vi.fn()
const markAllRead = vi.fn()

// The notification calls and reads, whose outcomes each test chooses.
vi.mock(
  import('@/src/services/api/my-notifications'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    myNotificationsGetNotifications: (...args: unknown[]) =>
      getNotifications(...args),
    myNotificationsGetUnreadCount: (...args: unknown[]) =>
      getUnreadCount(...args),
    myNotificationsMarkRecordRead: (...args: unknown[]) =>
      markRecordRead(...args),
    myNotificationsMarkAllRead: (...args: unknown[]) => markAllRead(...args),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

// The server sends null, not an absent field, on the last page.
const emptyPage = { items: [], nextCursor: null }

/** Loads the list and the count, as the bell does, and returns the store. */
const loadedStore = async () => {
  getNotifications.mockResolvedValue(emptyPage)
  getUnreadCount.mockResolvedValue({ count: 3, isCapped: false })
  const store = createStore()
  // Held subscriptions, so an invalidation refetches rather than evicts.
  store.dispatch(
    notificationsApi.endpoints.getMyNotifications.initiate({ pageSize: 10 }),
  )
  store.dispatch(
    notificationsApi.endpoints.getUnreadNotificationCount.initiate(),
  )
  await waitForCalls()
  vi.clearAllMocks()
  getNotifications.mockResolvedValue(emptyPage)
  getUnreadCount.mockResolvedValue({ count: 0, isCapped: false })
  return store
}

const waitForCalls = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('notificationsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('passes the filter and page to the list endpoint', async () => {
    // Arrange
    getNotifications.mockResolvedValue(emptyPage)
    const store = createStore()

    // Act
    await store.dispatch(
      notificationsApi.endpoints.getMyNotifications.initiate({
        unreadOnly: true,
        pageSize: 25,
      }),
    )

    // Assert
    expect(getNotifications).toHaveBeenCalledWith({
      unreadOnly: true,
      before: undefined,
      pageSize: 25,
    })
  })

  it('refetches the list and the count after a record is marked read', async () => {
    // Arrange
    const store = await loadedStore()
    markRecordRead.mockResolvedValue(undefined)

    // Act
    await store.dispatch(
      notificationsApi.endpoints.markRecordNotificationsRead.initiate({
        ownerType: 'ppm.project',
        ownerId: 'p-1',
      }),
    )
    await waitForCalls()

    // Assert
    expect(markRecordRead).toHaveBeenCalledWith('ppm.project', 'p-1')
    expect(getNotifications).toHaveBeenCalledTimes(1)
    expect(getUnreadCount).toHaveBeenCalledTimes(1)
  })

  it.each([400, 403, 422])(
    'refetches nothing when marking read is refused with a %i',
    async (status) => {
      // Arrange
      const store = await loadedStore()
      markRecordRead.mockRejectedValue(refused({ status }))

      // Act
      await store.dispatch(
        notificationsApi.endpoints.markRecordNotificationsRead.initiate({
          ownerType: 'ppm.project',
          ownerId: 'p-1',
        }),
      )
      await waitForCalls()

      // Assert
      expect(getNotifications).not.toHaveBeenCalled()
      expect(getUnreadCount).not.toHaveBeenCalled()
    },
  )

  it('refetches after marking read fails with a 500, which may have saved', async () => {
    // Arrange
    const store = await loadedStore()
    markRecordRead.mockRejectedValue(refused({ status: 500 }))

    // Act
    await store.dispatch(
      notificationsApi.endpoints.markRecordNotificationsRead.initiate({
        ownerType: 'ppm.project',
        ownerId: 'p-1',
      }),
    )
    await waitForCalls()

    // Assert
    expect(getNotifications).toHaveBeenCalledTimes(1)
    expect(getUnreadCount).toHaveBeenCalledTimes(1)
  })

  it('refetches the list and the count after everything is marked read', async () => {
    // Arrange
    const store = await loadedStore()
    markAllRead.mockResolvedValue(undefined)

    // Act
    await store.dispatch(
      notificationsApi.endpoints.markAllNotificationsRead.initiate(),
    )
    await waitForCalls()

    // Assert
    expect(markAllRead).toHaveBeenCalledTimes(1)
    expect(getNotifications).toHaveBeenCalledTimes(1)
    expect(getUnreadCount).toHaveBeenCalledTimes(1)
  })
})

describe('notificationsApi paging', () => {
  const entry = (id: string) =>
    buildNotification({ record: buildNotifiedRecord({ id }) })

  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('asks for the next page with the cursor the last one gave', async () => {
    // Arrange
    getNotifications
      .mockResolvedValueOnce({ items: [entry('a')], nextCursor: 'cursor-1' })
      .mockResolvedValueOnce({ items: [entry('b')], nextCursor: undefined })
    const store = createStore()
    const arg = { pageSize: 1 }
    await store.dispatch(
      notificationsApi.endpoints.getMyNotifications.initiate(arg),
    )

    // Act
    await store.dispatch(
      notificationsApi.endpoints.getMyNotifications.initiate(arg, {
        direction: 'forward',
      }),
    )

    // Assert
    expect(getNotifications).toHaveBeenNthCalledWith(1, {
      unreadOnly: undefined,
      before: undefined,
      pageSize: 1,
    })
    expect(getNotifications).toHaveBeenNthCalledWith(2, {
      unreadOnly: undefined,
      before: 'cursor-1',
      pageSize: 1,
    })
    const state = notificationsApi.endpoints.getMyNotifications.select(arg)(
      store.getState(),
    )
    expect(
      state.data?.pages.flatMap((page) => page.items.map((i) => i.record.id)),
    ).toEqual(['a', 'b'])
    expect(state.hasNextPage).toBe(false)
  })

  it('starts again from the first page after a mark-read, following the refetched cursors', async () => {
    // Arrange — two pages loaded and held, as the Notifications page holds them.
    getNotifications
      .mockResolvedValueOnce({ items: [entry('a')], nextCursor: 'cursor-a' })
      .mockResolvedValueOnce({ items: [entry('b')], nextCursor: null })
    const store = createStore()
    const arg = { pageSize: 1 }
    store.dispatch(notificationsApi.endpoints.getMyNotifications.initiate(arg))
    await waitForCalls()
    await store.dispatch(
      notificationsApi.endpoints.getMyNotifications.initiate(arg, {
        direction: 'forward',
      }),
    )
    // Since then a new change moved record c to the top.
    getNotifications
      .mockResolvedValueOnce({ items: [entry('c')], nextCursor: 'cursor-c' })
      .mockResolvedValueOnce({ items: [entry('a')], nextCursor: 'cursor-a' })
    markAllRead.mockResolvedValue(undefined)

    // Act
    await store.dispatch(
      notificationsApi.endpoints.markAllNotificationsRead.initiate(),
    )
    await waitForCalls()

    // Assert — the refetch asks for the first page again, then the page after
    // its new last entry, not the stale stored cursor.
    expect(getNotifications).toHaveBeenNthCalledWith(3, {
      unreadOnly: undefined,
      before: undefined,
      pageSize: 1,
    })
    expect(getNotifications).toHaveBeenNthCalledWith(4, {
      unreadOnly: undefined,
      before: 'cursor-c',
      pageSize: 1,
    })
    const state = notificationsApi.endpoints.getMyNotifications.select(arg)(
      store.getState(),
    )
    expect(
      state.data?.pages.flatMap((page) => page.items.map((i) => i.record.id)),
    ).toEqual(['c', 'a'])
  })

  it('has no next page when the first page gives no cursor', async () => {
    // Arrange
    getNotifications.mockResolvedValue({
      items: [entry('a')],
      nextCursor: null,
    })
    const store = createStore()
    const arg = { pageSize: 1 }

    // Act
    await store.dispatch(
      notificationsApi.endpoints.getMyNotifications.initiate(arg),
    )

    // Assert
    const state = notificationsApi.endpoints.getMyNotifications.select(arg)(
      store.getState(),
    )
    expect(state.hasNextPage).toBe(false)
  })
})
