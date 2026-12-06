import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { productsApi } from './products-api'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { ProductDto } from '@/src/services/api/wayd.schemas'

const getProduct = vi.fn()
const updateProduct = vi.fn()
const deleteProduct = vi.fn()
const getProducts = vi.fn()

vi.mock(import('@/src/services/api/products'), async (importOriginal) => ({
  ...(await importOriginal()),
  productsGetProduct: (...args: unknown[]) => getProduct(...args),
  productsGetProducts: (...args: unknown[]) => getProducts(...args),
  productsUpdate: (...args: unknown[]) => updateProduct(...args),
  productsDelete: (...args: unknown[]) => deleteProduct(...args),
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
const product = { id: ID, key: 42 } as ProductDto

describe('productsApi', () => {
  beforeEach(() => {
    getProduct.mockReset()
    getProducts.mockReset()
    updateProduct.mockReset()
    deleteProduct.mockReset()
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
})
