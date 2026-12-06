import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { versionsApi } from './versions-api'
import { releasesApi } from './releases-api'
import { deploymentsApi } from './deployments-api'
import { deploymentEnvironmentsApi } from './deployment-environments-api'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { VersionDto } from '@/src/services/api/wayd.schemas'

const getVersion = vi.fn()
const getActivities = vi.fn()
const updateVersion = vi.fn()
const correctDates = vi.fn()
const markReleased = vi.fn()
const deleteVersion = vi.fn()
const getRelease = vi.fn()
const getDeployments = vi.fn()
const getEnvironments = vi.fn()

vi.mock(import('@/src/services/api/versions'), async (importOriginal) => ({
  ...(await importOriginal()),
  versionsGetVersion: (...args: unknown[]) => getVersion(...args),
  versionsGetActivities: (...args: unknown[]) => getActivities(...args),
  versionsUpdate: (...args: unknown[]) => updateVersion(...args),
  versionsCorrectDates: (...args: unknown[]) => correctDates(...args),
  versionsMarkReleased: (...args: unknown[]) => markReleased(...args),
  versionsDelete: (...args: unknown[]) => deleteVersion(...args),
}))

vi.mock(import('@/src/services/api/releases'), async (importOriginal) => ({
  ...(await importOriginal()),
  releasesGetRelease: (...args: unknown[]) => getRelease(...args),
}))

vi.mock(import('@/src/services/api/deployments'), async (importOriginal) => ({
  ...(await importOriginal()),
  deploymentsGetDeployments: (...args: unknown[]) => getDeployments(...args),
}))

vi.mock(
  import('@/src/services/api/deployment-environments'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    deploymentEnvironmentsGetDeploymentEnvironments: (...args: unknown[]) =>
      getEnvironments(...args),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const ID = '11111111-1111-1111-1111-111111111111'
const KEY = '8'
const version = { id: ID, key: 8 } as VersionDto

const update = (store: ReturnType<typeof createStore>) =>
  store.dispatch(
    versionsApi.endpoints.updateVersion.initiate({
      id: ID,
      cacheKey: 8,
      request: {} as never,
    }),
  )

const markVersionReleased = (store: ReturnType<typeof createStore>) =>
  store.dispatch(
    versionsApi.endpoints.markVersionReleased.initiate({
      id: ID,
      cacheKey: 8,
      request: {} as never,
    }),
  )

describe('versionsApi', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getVersion.mockResolvedValue(version)
    getActivities.mockResolvedValue({ items: [], totalCount: 0 })
    getRelease.mockResolvedValue({ id: 'release-1', key: 3 })
    getDeployments.mockResolvedValue([])
    getEnvironments.mockResolvedValue([])
  })

  describe('updateVersion', () => {
    it.each([
      ['refetches the version after a change', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) updateVersion.mockRejectedValue(failure)
      else updateVersion.mockResolvedValue(null)
      const store = createStore()
      // The page reads it by key; the update names it by id.
      await store.dispatch(versionsApi.endpoints.getVersion.initiate(KEY))
      getVersion.mockClear()

      // Act
      await update(store)
      await flush()

      // Assert
      expect(updateVersion).toHaveBeenCalledTimes(1)
      expect(getVersion).toHaveBeenCalledTimes(refetches)
    })

    it.each([
      ['refetches them after a change', undefined, 1],
      ['refetches neither after a refusal', refused({ status: 400 }), 0],
    ])(
      'shows its new number on releases and deployments: %s',
      async (_, failure, refetches) => {
        // Arrange
        if (failure) updateVersion.mockRejectedValue(failure)
        else updateVersion.mockResolvedValue(null)
        const store = createStore()
        await store.dispatch(releasesApi.endpoints.getRelease.initiate('3'))
        await store.dispatch(
          deploymentsApi.endpoints.getDeployments.initiate(undefined),
        )
        getRelease.mockClear()
        getDeployments.mockClear()

        // Act
        await update(store)
        await flush()

        // Assert
        expect(updateVersion).toHaveBeenCalledTimes(1)
        expect(getRelease).toHaveBeenCalledTimes(refetches)
        expect(getDeployments).toHaveBeenCalledTimes(refetches)
      },
    )
  })

  describe('markVersionReleased', () => {
    it.each([
      ['refetches a release after a change', undefined, 1],
      ['refetches no release after a refusal', refused({ status: 400 }), 0],
    ])(
      '%s, which shows when its versions shipped',
      async (_, failure, refetches) => {
        // Arrange
        if (failure) markReleased.mockRejectedValue(failure)
        else markReleased.mockResolvedValue(null)
        const store = createStore()
        await store.dispatch(releasesApi.endpoints.getRelease.initiate('3'))
        getRelease.mockClear()

        // Act
        await markVersionReleased(store)
        await flush()

        // Assert
        expect(markReleased).toHaveBeenCalledTimes(1)
        expect(getRelease).toHaveBeenCalledTimes(refetches)
      },
    )
  })

  describe("a version's Activity", () => {
    const change = {
      'an update': (store: ReturnType<typeof createStore>) => {
        updateVersion.mockResolvedValue(null)
        return update(store)
      },
      'a date correction': (store: ReturnType<typeof createStore>) => {
        correctDates.mockResolvedValue(null)
        return store.dispatch(
          versionsApi.endpoints.correctVersionDates.initiate({
            id: ID,
            cacheKey: 8,
            request: {} as never,
          }),
        )
      },
      'marking it released': (store: ReturnType<typeof createStore>) => {
        markReleased.mockResolvedValue(null)
        return markVersionReleased(store)
      },
    }

    it.each(Object.keys(change) as (keyof typeof change)[])(
      'refetches after %s',
      async (name) => {
        // Arrange — the version page reads its Activity by id.
        const store = createStore()
        await store.dispatch(
          versionsApi.endpoints.getVersionActivities.initiate({ idOrKey: ID }),
        )
        getActivities.mockClear()

        // Act
        await change[name](store)
        await flush()

        // Assert
        expect(getActivities).toHaveBeenCalledTimes(1)
      },
    )
  })

  describe('deleteVersion', () => {
    it.each([
      ['refetches the environments after a delete', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange — the delete takes its deployments, which each environment counts.
      if (failure) deleteVersion.mockRejectedValue(failure)
      else deleteVersion.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        deploymentEnvironmentsApi.endpoints.getDeploymentEnvironments.initiate(
          undefined,
        ),
      )
      getEnvironments.mockClear()

      // Act
      await store.dispatch(versionsApi.endpoints.deleteVersion.initiate(ID))
      await flush()

      // Assert
      expect(deleteVersion).toHaveBeenCalledWith(ID)
      expect(getEnvironments).toHaveBeenCalledTimes(refetches)
    })
  })
})
