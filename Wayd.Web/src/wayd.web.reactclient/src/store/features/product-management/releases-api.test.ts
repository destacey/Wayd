import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { releasesApi } from './releases-api'
import { releasePackagesApi } from './release-packages-api'
import { incidentsApi } from './incidents-api'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { ReleaseDto } from '@/src/services/api/wayd.schemas'

const getRelease = vi.fn()
const getActivities = vi.fn()
const updateRelease = vi.fn()
const correctDates = vi.fn()
const setContents = vi.fn()
const deleteRelease = vi.fn()
const getPackages = vi.fn()
const getIncident = vi.fn()

vi.mock(import('@/src/services/api/releases'), async (importOriginal) => ({
  ...(await importOriginal()),
  releasesGetRelease: (...args: unknown[]) => getRelease(...args),
  releasesGetActivities: (...args: unknown[]) => getActivities(...args),
  releasesUpdate: (...args: unknown[]) => updateRelease(...args),
  releasesCorrectDates: (...args: unknown[]) => correctDates(...args),
  releasesSetContents: (...args: unknown[]) => setContents(...args),
  releasesDelete: (...args: unknown[]) => deleteRelease(...args),
}))

vi.mock(
  import('@/src/services/api/release-packages'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    releasePackagesGetReleasePackages: (...args: unknown[]) =>
      getPackages(...args),
  }),
)

vi.mock(import('@/src/services/api/incidents'), async (importOriginal) => ({
  ...(await importOriginal()),
  incidentsGetIncident: (...args: unknown[]) => getIncident(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const ID = '11111111-1111-1111-1111-111111111111'
const KEY = '42'
const release = { id: ID, key: 42 } as ReleaseDto

const update = (store: ReturnType<typeof createStore>) =>
  store.dispatch(
    releasesApi.endpoints.updateRelease.initiate({
      id: ID,
      cacheKey: 42,
      request: {} as never,
    }),
  )

describe('releasesApi', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getRelease.mockResolvedValue(release)
    getActivities.mockResolvedValue({ items: [], totalCount: 0 })
    getPackages.mockResolvedValue([])
    getIncident.mockResolvedValue({ id: 'incident-1', key: 7 })
  })

  describe('getRelease', () => {
    it.each([
      ['a 404', refused({ status: 404 })],
      ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ])('keeps %s as the error the page reads', async (_, failure) => {
      // Arrange
      getRelease.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        releasesApi.endpoints.getRelease.initiate(KEY),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })
  })

  describe('updateRelease', () => {
    it.each([
      ['refetches the release after a change', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) updateRelease.mockRejectedValue(failure)
      else updateRelease.mockResolvedValue(null)
      const store = createStore()
      // The page reads it by key; the update names it by id.
      await store.dispatch(releasesApi.endpoints.getRelease.initiate(KEY))
      getRelease.mockClear()

      // Act
      await update(store)
      await flush()

      // Assert
      expect(updateRelease).toHaveBeenCalledTimes(1)
      expect(getRelease).toHaveBeenCalledTimes(refetches)
    })

    it.each([
      ['refetches the incidents after a change', undefined, 1],
      ['refetches no incident after a refusal', refused({ status: 400 }), 0],
    ])('%s, which show its label', async (_, failure, refetches) => {
      // Arrange
      if (failure) updateRelease.mockRejectedValue(failure)
      else updateRelease.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(incidentsApi.endpoints.getIncident.initiate('7'))
      getIncident.mockClear()

      // Act
      await update(store)
      await flush()

      // Assert
      expect(updateRelease).toHaveBeenCalledTimes(1)
      expect(getIncident).toHaveBeenCalledTimes(refetches)
    })
  })

  describe("a release's Activity", () => {
    const change = {
      'an update': (store: ReturnType<typeof createStore>) => {
        updateRelease.mockResolvedValue(null)
        return update(store)
      },
      'a date correction': (store: ReturnType<typeof createStore>) => {
        correctDates.mockResolvedValue(null)
        return store.dispatch(
          releasesApi.endpoints.correctReleaseDates.initiate({
            id: ID,
            request: {} as never,
          }),
        )
      },
      'a change of contents': (store: ReturnType<typeof createStore>) => {
        setContents.mockResolvedValue(null)
        return store.dispatch(
          releasesApi.endpoints.setReleaseContents.initiate({
            id: ID,
            cacheKey: 42,
            request: {} as never,
          }),
        )
      },
    }

    it.each(Object.keys(change) as (keyof typeof change)[])(
      'refetches after %s',
      async (name) => {
        // Arrange — the release page reads its Activity by id.
        const store = createStore()
        await store.dispatch(
          releasesApi.endpoints.getReleaseActivities.initiate({ idOrKey: ID }),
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

  describe('deleteRelease', () => {
    it.each([
      ['refetches the packages after a delete', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange — a package becomes deletable once no release lists it.
      if (failure) deleteRelease.mockRejectedValue(failure)
      else deleteRelease.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        releasePackagesApi.endpoints.getReleasePackages.initiate(undefined),
      )
      getPackages.mockClear()

      // Act
      await store.dispatch(releasesApi.endpoints.deleteRelease.initiate(ID))
      await flush()

      // Assert
      expect(deleteRelease).toHaveBeenCalledWith(ID)
      expect(getPackages).toHaveBeenCalledTimes(refetches)
    })
  })
})
