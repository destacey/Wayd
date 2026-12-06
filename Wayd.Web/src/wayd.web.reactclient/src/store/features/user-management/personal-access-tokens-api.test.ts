import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { personalAccessTokensApi } from './personal-access-tokens-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getMyTokens = vi.fn()
const create = vi.fn()
const revoke = vi.fn()

// The generated personal access token client, so each endpoint's calls can be counted.
vi.mock(
  import('@/src/services/api/personal-access-tokens'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      personalAccessTokensGetMyTokens: (...args: unknown[]) =>
        getMyTokens(...args),
      personalAccessTokensCreate: (...args: unknown[]) => create(...args),
      personalAccessTokensRevoke: (...args: unknown[]) => revoke(...args),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/services/api/personal-access-tokens'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/services/api/personal-access-tokens')
    >),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('personalAccessTokensApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it.each([
    ['refetches the list after a create', null, 1],
    ['refetches nothing after a refused create', refused({ status: 422 }), 0],
  ])('%s', async (_, failure, refetches) => {
    // Arrange
    getMyTokens.mockResolvedValue([])
    if (failure) create.mockRejectedValue(failure)
    else create.mockResolvedValue({ id: 't-2', token: 'shown-once' })
    const store = createStore()
    const subscription = store.dispatch(
      personalAccessTokensApi.endpoints.getMyPersonalAccessTokens.initiate(),
    )
    await subscription
    getMyTokens.mockClear()

    // Act
    await store.dispatch(
      personalAccessTokensApi.endpoints.createPersonalAccessToken.initiate({
        name: 'CI',
        expiresAt: '2027-01-01T00:00:00Z' as never,
      }),
    )
    await flush()

    // Assert
    expect(create).toHaveBeenCalledTimes(1)
    expect(getMyTokens).toHaveBeenCalledTimes(refetches)
    subscription.unsubscribe()
  })

  it.each([
    ['refetches the list after a revoke', null, 1],
    ['refetches the list after a 404', refused({ status: 404 }), 1],
    ['refetches nothing after a 403', refused({ status: 403 }), 0],
  ])('%s', async (_, failure, refetches) => {
    // Arrange
    getMyTokens.mockResolvedValue([{ id: 't-1' }])
    if (failure) revoke.mockRejectedValue(failure)
    else revoke.mockResolvedValue(null)
    const store = createStore()
    const subscription = store.dispatch(
      personalAccessTokensApi.endpoints.getMyPersonalAccessTokens.initiate(),
    )
    await subscription
    getMyTokens.mockClear()

    // Act
    await store.dispatch(
      personalAccessTokensApi.endpoints.revokePersonalAccessToken.initiate(
        't-1',
      ),
    )
    await flush()

    // Assert
    expect(revoke).toHaveBeenCalledTimes(1)
    expect(getMyTokens).toHaveBeenCalledTimes(refetches)
    subscription.unsubscribe()
  })
})
