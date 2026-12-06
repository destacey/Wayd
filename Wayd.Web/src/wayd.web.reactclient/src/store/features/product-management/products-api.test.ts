import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { productsApi } from './products-api'
import { versionsApi } from './versions-api'
import { releasesApi } from './releases-api'
import { releasePackagesApi } from './release-packages-api'
import { incidentsApi } from './incidents-api'
import { deliveryOverviewApi } from './delivery-overview-api'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { ProductDto } from '@/src/services/api/wayd.schemas'

const getProduct = vi.fn()
const updateProduct = vi.fn()
const deleteProduct = vi.fn()
const getProducts = vi.fn()
const getActivities = vi.fn()
const changeStatus = vi.fn()
const tagProduct = vi.fn()
const reparentProduct = vi.fn()
const createProduct = vi.fn()
const getVersion = vi.fn()
const getRelease = vi.fn()
const getPackage = vi.fn()
const getIncident = vi.fn()
const getOverview = vi.fn()
const getRecentEvents = vi.fn()

vi.mock(import('@/src/services/api/products'), async (importOriginal) => ({
  ...(await importOriginal()),
  productsGetProduct: (...args: unknown[]) => getProduct(...args),
  productsGetProducts: (...args: unknown[]) => getProducts(...args),
  productsUpdate: (...args: unknown[]) => updateProduct(...args),
  productsDelete: (...args: unknown[]) => deleteProduct(...args),
  productsGetActivities: (...args: unknown[]) => getActivities(...args),
  productsChangeStatus: (...args: unknown[]) => changeStatus(...args),
  productsTag: (...args: unknown[]) => tagProduct(...args),
  productsReparent: (...args: unknown[]) => reparentProduct(...args),
  productsCreate: (...args: unknown[]) => createProduct(...args),
}))

vi.mock(import('@/src/services/api/versions'), async (importOriginal) => ({
  ...(await importOriginal()),
  versionsGetVersion: (...args: unknown[]) => getVersion(...args),
}))

vi.mock(import('@/src/services/api/releases'), async (importOriginal) => ({
  ...(await importOriginal()),
  releasesGetRelease: (...args: unknown[]) => getRelease(...args),
}))

vi.mock(
  import('@/src/services/api/release-packages'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    releasePackagesGetReleasePackage: (...args: unknown[]) =>
      getPackage(...args),
  }),
)

vi.mock(import('@/src/services/api/incidents'), async (importOriginal) => ({
  ...(await importOriginal()),
  incidentsGetIncident: (...args: unknown[]) => getIncident(...args),
}))

vi.mock(
  import('@/src/services/api/delivery-overview'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    deliveryOverviewGetDeliveryOverview: (...args: unknown[]) =>
      getOverview(...args),
    deliveryOverviewGetRecentDeliveryEvents: (...args: unknown[]) =>
      getRecentEvents(...args),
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
const KEY = '42'
const product = { id: ID, key: 42 } as ProductDto

describe('productsApi', () => {
  beforeEach(() => {
    getProduct.mockReset()
    getProducts.mockReset()
    updateProduct.mockReset()
    deleteProduct.mockReset()
    getActivities.mockReset()
    changeStatus.mockReset()
    tagProduct.mockReset()
    reparentProduct.mockReset()
    createProduct.mockReset()
  })

  describe('getProduct', () => {
    it('returns the product the API answers with', async () => {
      // Arrange
      getProduct.mockResolvedValue(product)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        productsApi.endpoints.getProduct.initiate(KEY),
      )

      // Assert
      expect(result.data).toEqual(product)
    })

    it.each([
      ['a 404', refused({ status: 404 })],
      ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ])('keeps %s as the error the page reads', async (_, failure) => {
      // Arrange
      getProduct.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        productsApi.endpoints.getProduct.initiate(KEY),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })
  })

  describe('updateProduct', () => {
    it('keeps a refused update as an error', async () => {
      // Arrange
      const failure = refused({
        status: 422,
        errors: { Name: ['The name is required.'] },
      })
      updateProduct.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        productsApi.endpoints.updateProduct.initiate({
          id: ID,
          request: {} as never,
        }),
      )

      // Assert
      expect(result.error).toEqual(failure)
    })

    it.each([
      ['refetches the product after a change', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a conflict', refused({ status: 409 }), 1],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) updateProduct.mockRejectedValue(failure)
      else updateProduct.mockResolvedValue(null)
      getProduct.mockResolvedValue(product)
      const store = createStore()
      // The page reads it by key; the update names it by id.
      await store.dispatch(productsApi.endpoints.getProduct.initiate(KEY))
      getProduct.mockClear()

      // Act
      await store.dispatch(
        productsApi.endpoints.updateProduct.initiate({
          id: ID,
          request: {} as never,
        }),
      )
      await flush()

      // Assert
      expect(getProduct).toHaveBeenCalledTimes(refetches)
    })
  })

  describe('deleteProduct', () => {
    it.each([
      ['refetches the list after a delete', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) deleteProduct.mockRejectedValue(failure)
      else deleteProduct.mockResolvedValue(null)
      getProducts.mockResolvedValue([product])
      const store = createStore()
      await store.dispatch(
        productsApi.endpoints.getProducts.initiate(undefined),
      )
      getProducts.mockClear()

      // Act
      await store.dispatch(productsApi.endpoints.deleteProduct.initiate(ID))
      await flush()

      // Assert
      expect(getProducts).toHaveBeenCalledTimes(refetches)
    })
  })

  describe("a product's Activity", () => {
    const OTHER_ID = '22222222-2222-2222-2222-222222222222'

    const change = {
      'an update': (store: ReturnType<typeof createStore>) => {
        updateProduct.mockResolvedValue(null)
        return store.dispatch(
          productsApi.endpoints.updateProduct.initiate({
            id: ID,
            request: {} as never,
          }),
        )
      },
      'a status change': (store: ReturnType<typeof createStore>) => {
        changeStatus.mockResolvedValue(null)
        return store.dispatch(
          productsApi.endpoints.changeProductStatus.initiate({
            id: ID,
            request: {} as never,
          }),
        )
      },
      'a tag': (store: ReturnType<typeof createStore>) => {
        tagProduct.mockResolvedValue(null)
        return store.dispatch(
          productsApi.endpoints.tagProduct.initiate({
            id: ID,
            tagId: 'tag-1',
          }),
        )
      },
    }

    it.each(Object.keys(change) as (keyof typeof change)[])(
      'refetches after %s',
      async (name) => {
        // Arrange — the product page reads its Activity by id.
        getActivities.mockResolvedValue({ items: [], totalCount: 0 })
        const store = createStore()
        await store.dispatch(
          productsApi.endpoints.getProductActivities.initiate({ idOrKey: ID }),
        )
        getActivities.mockClear()

        // Act
        await change[name](store)
        await flush()

        // Assert
        expect(getActivities).toHaveBeenCalledTimes(1)
      },
    )

    it("refetches another product's Activity after a move", async () => {
      // Arrange — a move is listed on the parent it left, which the request does not name.
      getActivities.mockResolvedValue({ items: [], totalCount: 0 })
      reparentProduct.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        productsApi.endpoints.getProductActivities.initiate({
          idOrKey: OTHER_ID,
        }),
      )
      getActivities.mockClear()

      // Act
      await store.dispatch(
        productsApi.endpoints.reparentProduct.initiate({
          id: ID,
          request: {} as never,
        }),
      )
      await flush()

      // Assert
      expect(getActivities).toHaveBeenCalledTimes(1)
    })
  })

  describe("records that print a product's name", () => {
    // Each record is read by its own key, which is neither the product's id nor its key.
    const holder = {
      'a version': {
        fetch: getVersion,
        load: (store: ReturnType<typeof createStore>) =>
          store.dispatch(versionsApi.endpoints.getVersion.initiate('7')),
      },
      'a release': {
        fetch: getRelease,
        load: (store: ReturnType<typeof createStore>) =>
          store.dispatch(releasesApi.endpoints.getRelease.initiate('7')),
      },
      'a release package': {
        fetch: getPackage,
        load: (store: ReturnType<typeof createStore>) =>
          store.dispatch(
            releasePackagesApi.endpoints.getReleasePackage.initiate('7'),
          ),
      },
      'an incident': {
        fetch: getIncident,
        load: (store: ReturnType<typeof createStore>) =>
          store.dispatch(incidentsApi.endpoints.getIncident.initiate('7')),
      },
    }

    describe.each(Object.keys(holder) as (keyof typeof holder)[])(
      '%s',
      (name) => {
        it.each([
          ['refetches after an update', undefined, 1],
          ['refetches nothing after a 422', refused({ status: 422 }), 0],
        ])('%s', async (_, failure, refetches) => {
          // Arrange
          if (failure) updateProduct.mockRejectedValue(failure)
          else updateProduct.mockResolvedValue(null)
          const { fetch, load } = holder[name]
          fetch.mockReset().mockResolvedValue({ id: 'record-1', key: 7 })
          const store = createStore()
          await load(store)
          fetch.mockClear()

          // Act
          await store.dispatch(
            productsApi.endpoints.updateProduct.initiate({
              id: ID,
              request: {} as never,
            }),
          )
          await flush()

          // Assert
          expect(fetch).toHaveBeenCalledTimes(refetches)
        })
      },
    )
  })

  describe('the delivery overview and feed', () => {
    // Both list the catalog's products by name; the overview has a row for each.
    const change = {
      'a create': (store: ReturnType<typeof createStore>) => {
        createProduct.mockResolvedValue({ id: ID, key: 42 })
        return store.dispatch(
          productsApi.endpoints.createProduct.initiate({} as never),
        )
      },
      'an update': (store: ReturnType<typeof createStore>) => {
        updateProduct.mockResolvedValue(null)
        return store.dispatch(
          productsApi.endpoints.updateProduct.initiate({
            id: ID,
            request: {} as never,
          }),
        )
      },
      'a move': (store: ReturnType<typeof createStore>) => {
        reparentProduct.mockResolvedValue(null)
        return store.dispatch(
          productsApi.endpoints.reparentProduct.initiate({
            id: ID,
            request: {} as never,
          }),
        )
      },
      'a delete': (store: ReturnType<typeof createStore>) => {
        deleteProduct.mockResolvedValue(null)
        return store.dispatch(productsApi.endpoints.deleteProduct.initiate(ID))
      },
    }

    it.each(Object.keys(change) as (keyof typeof change)[])(
      'refetch after %s',
      async (name) => {
        // Arrange
        getOverview.mockReset().mockResolvedValue({ activity: [] })
        getRecentEvents.mockReset().mockResolvedValue([])
        const store = createStore()
        await store.dispatch(
          deliveryOverviewApi.endpoints.getDeliveryOverview.initiate({
            from: '2026-01-01',
            to: '2026-03-31',
          }),
        )
        await store.dispatch(
          deliveryOverviewApi.endpoints.getRecentDeliveryEvents.initiate(
            undefined,
          ),
        )
        getOverview.mockClear()
        getRecentEvents.mockClear()

        // Act
        await change[name](store)
        await flush()

        // Assert
        expect(getOverview).toHaveBeenCalledTimes(1)
        expect(getRecentEvents).toHaveBeenCalledTimes(1)
      },
    )

    it('refetch nothing after a refused update', async () => {
      // Arrange
      updateProduct.mockRejectedValue(refused({ status: 422 }))
      getOverview.mockReset().mockResolvedValue({ activity: [] })
      getRecentEvents.mockReset().mockResolvedValue([])
      const store = createStore()
      await store.dispatch(
        deliveryOverviewApi.endpoints.getDeliveryOverview.initiate({
          from: '2026-01-01',
          to: '2026-03-31',
        }),
      )
      await store.dispatch(
        deliveryOverviewApi.endpoints.getRecentDeliveryEvents.initiate(
          undefined,
        ),
      )
      getOverview.mockClear()
      getRecentEvents.mockClear()

      // Act
      await store.dispatch(
        productsApi.endpoints.updateProduct.initiate({
          id: ID,
          request: {} as never,
        }),
      )
      await flush()

      // Assert
      expect(getOverview).not.toHaveBeenCalled()
      expect(getRecentEvents).not.toHaveBeenCalled()
    })
  })
})
