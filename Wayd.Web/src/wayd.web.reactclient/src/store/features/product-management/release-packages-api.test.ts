import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { releasePackagesApi } from './release-packages-api'
import { releasesApi } from './releases-api'
import { deploymentEnvironmentsApi } from './deployment-environments-api'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { ReleasePackageDto } from '@/src/services/api/wayd.schemas'

const getPackage = vi.fn()
const getActivities = vi.fn()
const setManifest = vi.fn()
const markReleased = vi.fn()
const deletePackage = vi.fn()
const getReleases = vi.fn()
const getRelease = vi.fn()
const getRollout = vi.fn()
const getEnvironments = vi.fn()

vi.mock(
  import('@/src/services/api/release-packages'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    releasePackagesGetReleasePackage: (...args: unknown[]) =>
      getPackage(...args),
    releasePackagesGetActivities: (...args: unknown[]) =>
      getActivities(...args),
    releasePackagesSetManifest: (...args: unknown[]) => setManifest(...args),
    releasePackagesMarkReleased: (...args: unknown[]) => markReleased(...args),
    releasePackagesDelete: (...args: unknown[]) => deletePackage(...args),
  }),
)

vi.mock(import('@/src/services/api/releases'), async (importOriginal) => ({
  ...(await importOriginal()),
  releasesGetReleases: (...args: unknown[]) => getReleases(...args),
  releasesGetRelease: (...args: unknown[]) => getRelease(...args),
}))

vi.mock(
  import('@/src/services/api/deployment-environments'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    deploymentEnvironmentsGetRollout: (...args: unknown[]) =>
      getRollout(...args),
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
const KEY = '5'
const releasePackage = { id: ID, key: 5 } as ReleasePackageDto

const setPackageManifest = (store: ReturnType<typeof createStore>) =>
  store.dispatch(
    releasePackagesApi.endpoints.setReleasePackageManifest.initiate({
      id: ID,
      cacheKey: 5,
      request: {} as never,
    }),
  )

describe('releasePackagesApi', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getPackage.mockResolvedValue(releasePackage)
    getActivities.mockResolvedValue({ items: [], totalCount: 0 })
    getReleases.mockResolvedValue([])
    getRelease.mockResolvedValue({ id: 'release-1', key: 3 })
    getRollout.mockResolvedValue([])
    getEnvironments.mockResolvedValue([])
  })

  describe('setReleasePackageManifest', () => {
    it.each([
      ['refetches the package after a change', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) setManifest.mockRejectedValue(failure)
      else setManifest.mockResolvedValue(null)
      const store = createStore()
      // The page reads it by key; the change names it by id.
      await store.dispatch(
        releasePackagesApi.endpoints.getReleasePackage.initiate(KEY),
      )
      getPackage.mockClear()

      // Act
      await setPackageManifest(store)
      await flush()

      // Assert
      expect(setManifest).toHaveBeenCalledTimes(1)
      expect(getPackage).toHaveBeenCalledTimes(refetches)
    })

    it.each([
      ['refetches them after a change', undefined, 1],
      ['refetches neither after a refusal', refused({ status: 400 }), 0],
    ])(
      'changes which versions its releases and the rollout reach: %s',
      async (_, failure, refetches) => {
        // Arrange
        if (failure) setManifest.mockRejectedValue(failure)
        else setManifest.mockResolvedValue(null)
        const store = createStore()
        await store.dispatch(
          releasesApi.endpoints.getReleases.initiate({
            containingVersionId: 'version-1',
          }),
        )
        await store.dispatch(
          deploymentEnvironmentsApi.endpoints.getEnvironmentRollout.initiate(
            undefined,
          ),
        )
        getReleases.mockClear()
        getRollout.mockClear()

        // Act
        await setPackageManifest(store)
        await flush()

        // Assert
        expect(setManifest).toHaveBeenCalledTimes(1)
        expect(getReleases).toHaveBeenCalledTimes(refetches)
        expect(getRollout).toHaveBeenCalledTimes(refetches)
      },
    )

    it('refetches its Activity after a change', async () => {
      // Arrange — the package page reads its Activity by id.
      setManifest.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        releasePackagesApi.endpoints.getReleasePackageActivities.initiate({
          idOrKey: ID,
        }),
      )
      getActivities.mockClear()

      // Act
      await setPackageManifest(store)
      await flush()

      // Assert
      expect(getActivities).toHaveBeenCalledTimes(1)
    })
  })

  describe('markReleasePackageReleased', () => {
    it.each([
      ['refetches a release after a change', undefined, 1],
      ['refetches no release after a refusal', refused({ status: 400 }), 0],
    ])(
      '%s, which shows when its packages shipped',
      async (_, failure, refetches) => {
        // Arrange
        if (failure) markReleased.mockRejectedValue(failure)
        else markReleased.mockResolvedValue(null)
        const store = createStore()
        await store.dispatch(releasesApi.endpoints.getRelease.initiate('3'))
        getRelease.mockClear()

        // Act
        await store.dispatch(
          releasePackagesApi.endpoints.markReleasePackageReleased.initiate({
            id: ID,
            cacheKey: 5,
            request: {} as never,
          }),
        )
        await flush()

        // Assert
        expect(markReleased).toHaveBeenCalledTimes(1)
        expect(getRelease).toHaveBeenCalledTimes(refetches)
      },
    )
  })

  describe('deleteReleasePackage', () => {
    it.each([
      ['refetches the environments after a delete', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange — the delete takes its deployments, which each environment counts.
      if (failure) deletePackage.mockRejectedValue(failure)
      else deletePackage.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        deploymentEnvironmentsApi.endpoints.getDeploymentEnvironments.initiate(
          undefined,
        ),
      )
      getEnvironments.mockClear()

      // Act
      await store.dispatch(
        releasePackagesApi.endpoints.deleteReleasePackage.initiate(ID),
      )
      await flush()

      // Assert
      expect(deletePackage).toHaveBeenCalledWith(ID)
      expect(getEnvironments).toHaveBeenCalledTimes(refetches)
    })
  })
})
