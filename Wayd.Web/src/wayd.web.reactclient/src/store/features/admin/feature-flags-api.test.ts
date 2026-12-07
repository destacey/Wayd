import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { clientFeatureFlagsApi } from '../feature-flags-api'
import { featureFlagsApi } from './feature-flags-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getFlags = vi.fn()
const getEnabledFlags = vi.fn()
const toggle = vi.fn()

// The generated feature flags client, so each endpoint's calls can be counted.
vi.mock(import('@/src/services/api/feature-flags'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    featureFlagsFeatureFlags: () => getFlags(),
    featureFlagsGetEnabledFeatureFlags: () => getEnabledFlags(),
    featureFlagsToggle: (...args: unknown[]) => toggle(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/feature-flags'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/feature-flags')>),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const flag = { id: 3, name: 'roadmaps', isEnabled: false }

describe('featureFlagsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getFlags.mockResolvedValue([flag])
    getEnabledFlags.mockResolvedValue([])
  })

  it('returns a failed load as the error, without logging it', async () => {
    // Arrange
    const failure = refused({ status: 500 })
    getFlags.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()

    // Act
    const result = await store.dispatch(
      featureFlagsApi.endpoints.getFeatureFlags.initiate(),
    )

    // Assert
    expect(result.error).toEqual(failure)
    expect(consoleError).not.toHaveBeenCalled()
  })

  describe('toggleFeatureFlag', () => {
    it.each([
      ['refetches the flags and the enabled set after a toggle', null, 1],
      ['refetches nothing after a 403', refused({ status: 403 }), 0],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      [
        'refetches after a 500, which may have saved',
        refused({ status: 500 }),
        1,
      ],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) toggle.mockRejectedValue(failure)
      else toggle.mockResolvedValue(undefined)
      const store = createStore()
      const flags = store.dispatch(
        featureFlagsApi.endpoints.getFeatureFlags.initiate(),
      )
      const enabled = store.dispatch(
        clientFeatureFlagsApi.endpoints.getClientFeatureFlags.initiate(),
      )
      await Promise.all([flags, enabled])
      getFlags.mockClear()
      getEnabledFlags.mockClear()

      // Act
      await store.dispatch(
        featureFlagsApi.endpoints.toggleFeatureFlag.initiate({
          id: flag.id,
          isEnabled: true,
        }),
      )
      await flush()

      // Assert
      expect(getFlags).toHaveBeenCalledTimes(refetches)
      expect(getEnabledFlags).toHaveBeenCalledTimes(refetches)
      flags.unsubscribe()
      enabled.unsubscribe()
    })

    it('puts the switch back when the toggle is refused', async () => {
      // Arrange
      toggle.mockRejectedValue(refused({ status: 403 }))
      const store = createStore()
      const flags = store.dispatch(
        featureFlagsApi.endpoints.getFeatureFlags.initiate(),
      )
      await flags

      // Act
      await store.dispatch(
        featureFlagsApi.endpoints.toggleFeatureFlag.initiate({
          id: flag.id,
          isEnabled: true,
        }),
      )

      // Assert
      const after = featureFlagsApi.endpoints.getFeatureFlags.select()(
        store.getState(),
      )
      expect(after.data?.[0].isEnabled).toBe(false)
      flags.unsubscribe()
    })
  })
})
