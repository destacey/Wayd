import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { incidentsApi } from './incidents-api'
import { productsApi } from './products-api'
import { releasesApi } from './releases-api'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { IncidentDto } from '@/src/services/api/wayd.schemas'

const getIncident = vi.fn()
const updateDetails = vi.fn()
const applyAction = vi.fn()
const createIncident = vi.fn()
const getProduct = vi.fn()
const getRelease = vi.fn()

vi.mock(import('@/src/services/api/incidents'), async (importOriginal) => ({
  ...(await importOriginal()),
  incidentsGetIncident: (...args: unknown[]) => getIncident(...args),
  incidentsUpdateDetails: (...args: unknown[]) => updateDetails(...args),
  incidentsApplyIncidentWorkflowAction: (...args: unknown[]) =>
    applyAction(...args),
  incidentsCreate: (...args: unknown[]) => createIncident(...args),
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
const KEY = '7'
const incident = { id: ID, key: 7 } as IncidentDto

/** Loads the incident by key, and a product and a release it may be active against. */
const loadReaders = async (store: ReturnType<typeof createStore>) => {
  await store.dispatch(incidentsApi.endpoints.getIncident.initiate(KEY))
  await store.dispatch(productsApi.endpoints.getProduct.initiate('42'))
  await store.dispatch(releasesApi.endpoints.getRelease.initiate('3'))
  getIncident.mockClear()
  getProduct.mockClear()
  getRelease.mockClear()
}

describe('incidentsApi', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getIncident.mockResolvedValue(incident)
    getProduct.mockResolvedValue({ id: 'product-1', key: 42 })
    getRelease.mockResolvedValue({ id: 'release-1', key: 3 })
  })

  describe('updateIncidentDetails', () => {
    it.each([
      ['refetches them after a change', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])(
      'moves the incident and what it is active against: %s',
      async (_, failure, refetches) => {
        // Arrange — the page reads it by key; the update names it by id.
        if (failure) updateDetails.mockRejectedValue(failure)
        else updateDetails.mockResolvedValue(null)
        const store = createStore()
        await loadReaders(store)

        // Act
        await store.dispatch(
          incidentsApi.endpoints.updateIncidentDetails.initiate({
            id: ID,
          } as never),
        )
        await flush()

        // Assert
        expect(updateDetails).toHaveBeenCalledTimes(1)
        expect(getIncident).toHaveBeenCalledTimes(refetches)
        expect(getProduct).toHaveBeenCalledTimes(refetches)
        expect(getRelease).toHaveBeenCalledTimes(refetches)
      },
    )
  })

  describe('applyIncidentWorkflowAction', () => {
    it.each([
      ['refetches them after a change', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 400 }), 0],
    ])(
      'may end the incident, so its products and releases: %s',
      async (_, failure, refetches) => {
        // Arrange
        if (failure) applyAction.mockRejectedValue(failure)
        else applyAction.mockResolvedValue(null)
        const store = createStore()
        await loadReaders(store)

        // Act
        await store.dispatch(
          incidentsApi.endpoints.applyIncidentWorkflowAction.initiate({
            id: ID,
            idOrKey: KEY,
            request: {} as never,
          }),
        )
        await flush()

        // Assert
        expect(applyAction).toHaveBeenCalledTimes(1)
        expect(getIncident).toHaveBeenCalledTimes(refetches)
        expect(getProduct).toHaveBeenCalledTimes(refetches)
        expect(getRelease).toHaveBeenCalledTimes(refetches)
      },
    )
  })

  describe('createIncident', () => {
    it.each([
      ['refetches them after a create', undefined, 1],
      ['refetches neither after a refusal', refused({ status: 422 }), 0],
    ])(
      'makes an incident active on its products and releases: %s',
      async (_, failure, refetches) => {
        // Arrange
        if (failure) createIncident.mockRejectedValue(failure)
        else createIncident.mockResolvedValue({ id: 'new', key: 8 })
        const store = createStore()
        await loadReaders(store)

        // Act
        await store.dispatch(
          incidentsApi.endpoints.createIncident.initiate({} as never),
        )
        await flush()

        // Assert
        expect(createIncident).toHaveBeenCalledTimes(1)
        expect(getProduct).toHaveBeenCalledTimes(refetches)
        expect(getRelease).toHaveBeenCalledTimes(refetches)
      },
    )
  })
})
