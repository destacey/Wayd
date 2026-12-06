import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { productTagsApi } from './product-tags-api'
import { productTagCategoriesApi } from './product-tag-categories-api'
import { productsApi } from './products-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const searchTags = vi.fn()
const updateFreeTag = vi.fn()
const getCategories = vi.fn()
const renameTag = vi.fn()
const updateCategory = vi.fn()
const mergeTag = vi.fn()
const deleteFreeTag = vi.fn()
const getProduct = vi.fn()
const getActivities = vi.fn()
const deleteProduct = vi.fn()

vi.mock(import('@/src/services/api/products'), async (importOriginal) => ({
  ...(await importOriginal()),
  productsGetProduct: (...args: unknown[]) => getProduct(...args),
  productsGetActivities: (...args: unknown[]) => getActivities(...args),
  productsDelete: (...args: unknown[]) => deleteProduct(...args),
}))

vi.mock(import('@/src/services/api/product-tags'), async (importOriginal) => ({
  ...(await importOriginal()),
  productTagsSearch: (...args: unknown[]) => searchTags(...args),
  productTagsUpdateFreeTag: (...args: unknown[]) => updateFreeTag(...args),
  productTagsMerge: (...args: unknown[]) => mergeTag(...args),
  productTagsDeleteFreeTag: (...args: unknown[]) => deleteFreeTag(...args),
}))

vi.mock(
  import('@/src/services/api/product-tag-categories'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    productTagCategoriesGetProductTagCategories: (...args: unknown[]) =>
      getCategories(...args),
    productTagCategoriesRenameTag: (...args: unknown[]) => renameTag(...args),
    productTagCategoriesUpdate: (...args: unknown[]) => updateCategory(...args),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

type Store = ReturnType<typeof createStore>

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('product tag slices', () => {
  beforeEach(() => {
    searchTags.mockReset().mockResolvedValue([])
    getCategories.mockReset().mockResolvedValue([])
    updateFreeTag.mockReset()
    renameTag.mockReset()
    for (const mock of [updateCategory, mergeTag, deleteFreeTag, deleteProduct])
      mock.mockReset().mockResolvedValue(null)
    getProduct.mockReset().mockResolvedValue({ id: 'product-1', key: 7 })
    getActivities.mockReset().mockResolvedValue({ items: [], totalCount: 0 })
  })

  describe('updateFreeProductTag', () => {
    it.each([
      ['refetches the tag list after a rename', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches after a conflict', refused({ status: 409 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) updateFreeTag.mockRejectedValue(failure)
      else updateFreeTag.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        productTagsApi.endpoints.searchProductTags.initiate(),
      )
      searchTags.mockClear()

      // Act
      const result = await store.dispatch(
        productTagsApi.endpoints.updateFreeProductTag.initiate({
          id: 'tag-1',
          name: 'Renamed',
        }),
      )
      await flush()

      // Assert
      expect(result.error).toEqual(failure)
      expect(searchTags).toHaveBeenCalledTimes(refetches)
    })
  })

  describe('renameProductTag', () => {
    it.each([
      ['refetches the categories after a rename', undefined, 1],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) renameTag.mockRejectedValue(failure)
      else renameTag.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        productTagCategoriesApi.endpoints.getProductTagCategories.initiate(
          undefined,
        ),
      )
      getCategories.mockClear()

      // Act
      const result = await store.dispatch(
        productTagCategoriesApi.endpoints.renameProductTag.initiate({
          categoryId: 'cat-1',
          tagId: 'tag-1',
          name: 'Renamed',
        }),
      )
      await flush()

      // Assert
      expect(result.error).toEqual(failure)
      expect(getCategories).toHaveBeenCalledTimes(refetches)
    })
  })

  describe('what products show', () => {
    it.each([
      [
        'renaming a category tag',
        (store: Store) =>
          store.dispatch(
            productTagCategoriesApi.endpoints.renameProductTag.initiate({
              categoryId: 'cat-1',
              tagId: 'tag-1',
              name: 'Renamed',
            }),
          ),
      ],
      [
        'renaming a category',
        (store: Store) =>
          store.dispatch(
            productTagCategoriesApi.endpoints.updateProductTagCategory.initiate(
              {
                id: 'cat-1',
                name: 'Renamed',
              } as never,
            ),
          ),
      ],
    ])('refetches a product after %s', async (_, change) => {
      // Arrange — a product's tags carry the tag's and category's names.
      renameTag.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(productsApi.endpoints.getProduct.initiate('7'))
      getProduct.mockClear()

      // Act
      await change(store)
      await flush()

      // Assert
      expect(getProduct).toHaveBeenCalledTimes(1)
    })

    it.each([
      [
        'a merge',
        (store: Store) =>
          store.dispatch(
            productTagsApi.endpoints.mergeProductTag.initiate({
              id: 'tag-1',
              targetTagId: 'tag-2',
            }),
          ),
      ],
      [
        'a free tag deleted',
        (store: Store) =>
          store.dispatch(
            productTagsApi.endpoints.deleteFreeProductTag.initiate('tag-1'),
          ),
      ],
    ])("refetches a product's Activity after %s", async (_, change) => {
      // Arrange
      const store = createStore()
      await store.dispatch(
        productsApi.endpoints.getProductActivities.initiate({
          idOrKey: 'product-1',
        }),
      )
      getActivities.mockClear()

      // Act
      await change(store)
      await flush()

      // Assert
      expect(getActivities).toHaveBeenCalledTimes(1)
    })

    it('refetches the tag categories after a product is deleted', async () => {
      // Arrange — each tag in a category carries its product count.
      const store = createStore()
      await store.dispatch(
        productTagCategoriesApi.endpoints.getProductTagCategories.initiate(
          undefined,
        ),
      )
      getCategories.mockClear()

      // Act
      await store.dispatch(productsApi.endpoints.deleteProduct.initiate('p-1'))
      await flush()

      // Assert
      expect(getCategories).toHaveBeenCalledTimes(1)
    })
  })
})
