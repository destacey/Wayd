import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { clientFeatureFlagsApi } from '../feature-flags-api'
import { modulesApi } from './modules-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getModules = vi.fn()
const setState = vi.fn()
const getEnabledFlags = vi.fn()

vi.mock(import('@/src/services/api/modules'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    modulesGetModules: () => getModules(),
    modulesSetModuleState: (...args: unknown[]) => setState(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/modules'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/modules')>),
}))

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

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('modulesApi setModuleState', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getModules.mockResolvedValue([])
    getEnabledFlags.mockResolvedValue([])
  })

  it.each([
    ['refetches the modules and the menus’ flags after a change', null, 1],
    ['refetches nothing after a 403', refused({ status: 403 }), 0],
    [
      'refetches after a 500, which may have saved',
      refused({ status: 500 }),
      1,
    ],
  ])('%s', async (_, failure, refetches) => {
    // Arrange
    if (failure) setState.mockRejectedValue(failure)
    else setState.mockResolvedValue(undefined)
    const store = createStore()
    const modules = store.dispatch(modulesApi.endpoints.getModules.initiate())
    const flags = store.dispatch(
      clientFeatureFlagsApi.endpoints.getClientFeatureFlags.initiate(),
    )
    await Promise.all([modules, flags])
    getModules.mockClear()
    getEnabledFlags.mockClear()

    // Act
    await store.dispatch(
      modulesApi.endpoints.setModuleState.initiate({
        name: 'demand-management',
        isEnabled: true,
      }),
    )
    await flush()

    // Assert
    expect(setState).toHaveBeenCalledWith('demand-management', {
      isEnabled: true,
    })
    expect(getModules).toHaveBeenCalledTimes(refetches)
    expect(getEnabledFlags).toHaveBeenCalledTimes(refetches)
    modules.unsubscribe()
    flags.unsubscribe()
  })
})
