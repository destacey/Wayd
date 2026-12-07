import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from './apiSlice'
import { clientFeatureFlagsApi } from './feature-flags-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getEnabledFlags = vi.fn()

// The generated feature flags client, so the load can fail on cue.
vi.mock(import('@/src/services/api/feature-flags'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    featureFlagsGetEnabledFeatureFlags: () => getEnabledFlags(),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/feature-flags'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/feature-flags')>),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

describe('clientFeatureFlagsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('returns the enabled flags', async () => {
    // Arrange
    getEnabledFlags.mockResolvedValue([{ name: 'roadmaps' }])
    const store = createStore()

    // Act
    const result = await store.dispatch(
      clientFeatureFlagsApi.endpoints.getClientFeatureFlags.initiate(),
    )

    // Assert
    expect(result.data).toEqual([{ name: 'roadmaps' }])
  })

  it('returns a failed load as the error, without logging it', async () => {
    // Arrange
    const failure = refused({ status: 500 })
    getEnabledFlags.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()

    // Act
    const result = await store.dispatch(
      clientFeatureFlagsApi.endpoints.getClientFeatureFlags.initiate(),
    )

    // Assert
    expect(result.error).toEqual(failure)
    expect(consoleError).not.toHaveBeenCalled()
  })
})
