import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { userSessionsApi } from './user-sessions-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getSessions = vi.fn()
const revokeSession = vi.fn()

// The generated session endpoints, so each one's calls can be counted.
vi.mock(import('@/src/services/api/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    authGetSessions: (...args: unknown[]) => getSessions(...args),
    authRevokeSession: (...args: unknown[]) => revokeSession(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/auth')>),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('userSessionsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it.each([
    ['refetches the list after a revoke', null, 1],
    ['refetches the list after a 404', refused({ status: 404 }), 1],
    ['refetches nothing after a 403', refused({ status: 403 }), 0],
  ])('%s', async (_, failure, refetches) => {
    // Arrange
    getSessions.mockResolvedValue([])
    if (failure) revokeSession.mockRejectedValue(failure)
    else revokeSession.mockResolvedValue(null)
    const store = createStore()
    const subscription = store.dispatch(
      userSessionsApi.endpoints.getMySessions.initiate(),
    )
    await subscription
    getSessions.mockClear()

    // Act
    const result = await store.dispatch(
      userSessionsApi.endpoints.revokeSession.initiate('s-2'),
    )
    await flush()

    // Assert
    expect(revokeSession).toHaveBeenCalledWith('s-2')
    expect(result.error).toBe(failure ?? undefined)
    expect(getSessions).toHaveBeenCalledTimes(refetches)
    subscription.unsubscribe()
  })
})
