import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { incidentSeveritySetsApi } from './incident-severity-sets-api'
import { incidentsApi } from './incidents-api'
import { productsApi } from './products-api'
import { releasesApi } from './releases-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getSets = vi.fn()
const updateSet = vi.fn()
const deleteSet = vi.fn()
const createSet = vi.fn()
const selectSet = vi.fn()
const setActive = vi.fn()
const getIncident = vi.fn()
const getProduct = vi.fn()
const getRelease = vi.fn()

vi.mock(
  import('@/src/services/api/incident-severity-sets'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    incidentSeveritySetsGetSets: (...args: unknown[]) => getSets(...args),
    incidentSeveritySetsUpdate: (...args: unknown[]) => updateSet(...args),
    incidentSeveritySetsDelete: (...args: unknown[]) => deleteSet(...args),
    incidentSeveritySetsCreate: (...args: unknown[]) => createSet(...args),
    incidentSeveritySetsSelectSet: (...args: unknown[]) => selectSet(...args),
    incidentSeveritySetsSetActiveStatus: (...args: unknown[]) =>
      setActive(...args),
  }),
)

vi.mock(import('@/src/services/api/incidents'), async (importOriginal) => ({
  ...(await importOriginal()),
  incidentsGetIncident: (...args: unknown[]) => getIncident(...args),
}))

vi.mock(import('@/src/services/api/products'), async (importOriginal) => ({
  ...(await importOriginal()),
  productsGetProduct: (...args: unknown[]) => getProduct(...args),
}))

vi.mock(import('@/src/services/api/releases'), async (importOriginal) => ({
  ...(await importOriginal()),
  releasesGetRelease: (...args: unknown[]) => getRelease(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const ID = '11111111-1111-1111-1111-111111111111'

describe('incidentSeveritySetsApi', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getSets.mockResolvedValue([])
    getIncident.mockResolvedValue({ id: 'incident-1', key: 7 })
    getProduct.mockResolvedValue({ id: 'product-1', key: 42 })
    getRelease.mockResolvedValue({ id: 'release-1', key: 3 })
  })

  describe('updateIncidentSeveritySet', () => {
    it.each([
      ['refetches them after a change', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])(
      "shows a level's new name on the sets, incidents, products and releases: %s",
      async (_, failure, refetches) => {
        // Arrange
        if (failure) updateSet.mockRejectedValue(failure)
        else updateSet.mockResolvedValue(null)
        const store = createStore()
        await store.dispatch(
          incidentSeveritySetsApi.endpoints.getIncidentSeveritySets.initiate(),
        )
        await store.dispatch(incidentsApi.endpoints.getIncident.initiate('7'))
        await store.dispatch(productsApi.endpoints.getProduct.initiate('42'))
        await store.dispatch(releasesApi.endpoints.getRelease.initiate('3'))
        vi.clearAllMocks()

        // Act
        await store.dispatch(
          incidentSeveritySetsApi.endpoints.updateIncidentSeveritySet.initiate({
            id: ID,
          } as never),
        )
        await flush()

        // Assert
        expect(updateSet).toHaveBeenCalledTimes(1)
        expect(getSets).toHaveBeenCalledTimes(refetches)
        expect(getIncident).toHaveBeenCalledTimes(refetches)
        expect(getProduct).toHaveBeenCalledTimes(refetches)
        expect(getRelease).toHaveBeenCalledTimes(refetches)
      },
    )
  })

  describe('deleteIncidentSeveritySet', () => {
    it.each([
      ['refetches the sets after a delete', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) deleteSet.mockRejectedValue(failure)
      else deleteSet.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        incidentSeveritySetsApi.endpoints.getIncidentSeveritySets.initiate(),
      )
      getSets.mockClear()

      // Act
      await store.dispatch(
        incidentSeveritySetsApi.endpoints.deleteIncidentSeveritySet.initiate(
          ID,
        ),
      )
      await flush()

      // Assert
      expect(deleteSet).toHaveBeenCalledWith(ID)
      expect(getSets).toHaveBeenCalledTimes(refetches)
    })
  })

  // The settings page leaves the list's refresh to these tags.
  describe.each([
    [
      'createIncidentSeveritySet',
      createSet,
      (store: ReturnType<typeof createStore>) =>
        store.dispatch(
          incidentSeveritySetsApi.endpoints.createIncidentSeveritySet.initiate(
            {} as never,
          ),
        ),
    ],
    [
      'selectIncidentSeveritySet',
      selectSet,
      (store: ReturnType<typeof createStore>) =>
        store.dispatch(
          incidentSeveritySetsApi.endpoints.selectIncidentSeveritySet.initiate({
            severitySetId: ID,
          }),
        ),
    ],
    [
      'setIncidentSeveritySetActiveStatus',
      setActive,
      (store: ReturnType<typeof createStore>) =>
        store.dispatch(
          incidentSeveritySetsApi.endpoints.setIncidentSeveritySetActiveStatus.initiate(
            { id: ID, isActive: false },
          ),
        ),
    ],
  ])('%s', (_, call, change) => {
    it.each([
      ['refetches the sets after a change', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 400 }), 0],
    ])('%s', async (_case, failure, refetches) => {
      // Arrange
      if (failure) call.mockRejectedValue(failure)
      else call.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        incidentSeveritySetsApi.endpoints.getIncidentSeveritySets.initiate(),
      )
      getSets.mockClear()

      // Act
      await change(store)
      await flush()

      // Assert
      expect(call).toHaveBeenCalledTimes(1)
      expect(getSets).toHaveBeenCalledTimes(refetches)
    })
  })
})
