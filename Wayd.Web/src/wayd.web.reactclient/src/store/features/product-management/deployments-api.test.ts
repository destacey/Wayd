import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { deploymentsApi } from './deployments-api'
import { versionsApi } from './versions-api'
import { releasePackagesApi } from './release-packages-api'
import { releasesApi } from './releases-api'
import { deploymentEnvironmentsApi } from './deployment-environments-api'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { DeploymentDto } from '@/src/services/api/wayd.schemas'

const getDeployment = vi.fn()
const getActivities = vi.fn()
const getHistory = vi.fn()
const failDeployment = vi.fn()
const succeedDeployment = vi.fn()
const startDeployment = vi.fn()
const getVersion = vi.fn()
const getVersionHistory = vi.fn()
const getVersionActivities = vi.fn()
const getPackage = vi.fn()
const getRelease = vi.fn()
const getEnvironments = vi.fn()

vi.mock(import('@/src/services/api/deployments'), async (importOriginal) => ({
  ...(await importOriginal()),
  deploymentsGetDeployment: (...args: unknown[]) => getDeployment(...args),
  deploymentsGetActivities: (...args: unknown[]) => getActivities(...args),
  deploymentsGetStatusHistory: (...args: unknown[]) => getHistory(...args),
  deploymentsFail: (...args: unknown[]) => failDeployment(...args),
  deploymentsSucceed: (...args: unknown[]) => succeedDeployment(...args),
  deploymentsStart: (...args: unknown[]) => startDeployment(...args),
}))

vi.mock(import('@/src/services/api/versions'), async (importOriginal) => ({
  ...(await importOriginal()),
  versionsGetVersion: (...args: unknown[]) => getVersion(...args),
  versionsGetStatusHistory: (...args: unknown[]) => getVersionHistory(...args),
  versionsGetActivities: (...args: unknown[]) => getVersionActivities(...args),
}))

vi.mock(
  import('@/src/services/api/release-packages'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    releasePackagesGetReleasePackage: (...args: unknown[]) =>
      getPackage(...args),
  }),
)

vi.mock(import('@/src/services/api/releases'), async (importOriginal) => ({
  ...(await importOriginal()),
  releasesGetRelease: (...args: unknown[]) => getRelease(...args),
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
const KEY = '12'
const deployment = { id: ID, key: 12 } as DeploymentDto

describe('deploymentsApi', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getDeployment.mockResolvedValue(deployment)
    getActivities.mockResolvedValue({ items: [], totalCount: 0 })
    getHistory.mockResolvedValue([])
    getVersion.mockResolvedValue({ id: 'version-1', key: 8 })
    getVersionHistory.mockResolvedValue([])
    getVersionActivities.mockResolvedValue({ items: [], totalCount: 0 })
    getPackage.mockResolvedValue({ id: 'package-1', key: 5 })
    getRelease.mockResolvedValue({ id: 'release-1', key: 3 })
    getEnvironments.mockResolvedValue([])
  })

  describe('failDeployment', () => {
    it.each([
      ['refetches the deployment after a change', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) failDeployment.mockRejectedValue(failure)
      else failDeployment.mockResolvedValue(null)
      const store = createStore()
      // The page reads it by key; the change names it by id.
      await store.dispatch(deploymentsApi.endpoints.getDeployment.initiate(KEY))
      await store.dispatch(
        deploymentsApi.endpoints.getDeploymentActivities.initiate({
          idOrKey: ID,
        }),
      )
      await store.dispatch(
        deploymentsApi.endpoints.getDeploymentStatusHistory.initiate(KEY),
      )
      getDeployment.mockClear()
      getActivities.mockClear()
      getHistory.mockClear()

      // Act
      await store.dispatch(
        deploymentsApi.endpoints.failDeployment.initiate({
          id: ID,
          cacheKey: 12,
          request: {} as never,
        }),
      )
      await flush()

      // Assert
      expect(failDeployment).toHaveBeenCalledTimes(1)
      expect(getDeployment).toHaveBeenCalledTimes(refetches)
      expect(getActivities).toHaveBeenCalledTimes(refetches)
      expect(getHistory).toHaveBeenCalledTimes(refetches)
    })
  })

  describe('succeedDeployment', () => {
    it.each([
      ['refetches them after a success', undefined, 1],
      ['refetches none after a refusal', refused({ status: 400 }), 0],
    ])(
      'may mark what it shipped released, so its version, package and release: %s',
      async (_, failure, refetches) => {
        // Arrange — a production success records the version and package as released.
        if (failure) succeedDeployment.mockRejectedValue(failure)
        else succeedDeployment.mockResolvedValue(null)
        const store = createStore()
        await store.dispatch(versionsApi.endpoints.getVersion.initiate('8'))
        await store.dispatch(
          versionsApi.endpoints.getVersionStatusHistory.initiate('8'),
        )
        await store.dispatch(
          versionsApi.endpoints.getVersionActivities.initiate({
            idOrKey: 'version-1',
          }),
        )
        await store.dispatch(
          releasePackagesApi.endpoints.getReleasePackage.initiate('5'),
        )
        await store.dispatch(releasesApi.endpoints.getRelease.initiate('3'))
        vi.clearAllMocks()

        // Act
        await store.dispatch(
          deploymentsApi.endpoints.succeedDeployment.initiate({
            id: ID,
            cacheKey: 12,
            request: {} as never,
          }),
        )
        await flush()

        // Assert
        expect(succeedDeployment).toHaveBeenCalledTimes(1)
        expect(getVersion).toHaveBeenCalledTimes(refetches)
        expect(getVersionHistory).toHaveBeenCalledTimes(refetches)
        expect(getVersionActivities).toHaveBeenCalledTimes(refetches)
        expect(getPackage).toHaveBeenCalledTimes(refetches)
        expect(getRelease).toHaveBeenCalledTimes(refetches)
      },
    )
  })

  describe('startDeployment', () => {
    it.each([
      ['refetches the environments after a start', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 422 }), 0],
    ])('%s, which count their deployments', async (_, failure, refetches) => {
      // Arrange
      if (failure) startDeployment.mockRejectedValue(failure)
      else startDeployment.mockResolvedValue({ id: 'new', key: 13 })
      const store = createStore()
      await store.dispatch(
        deploymentEnvironmentsApi.endpoints.getDeploymentEnvironments.initiate(
          undefined,
        ),
      )
      getEnvironments.mockClear()

      // Act
      await store.dispatch(
        deploymentsApi.endpoints.startDeployment.initiate({} as never),
      )
      await flush()

      // Assert
      expect(startDeployment).toHaveBeenCalledTimes(1)
      expect(getEnvironments).toHaveBeenCalledTimes(refetches)
    })
  })
})
