import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { productTagsApi } from './product-tags-api'
import { productTagCategoriesApi } from './product-tag-categories-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const searchTags = vi.fn()
const updateFreeTag = vi.fn()
const getCategories = vi.fn()
const renameTag = vi.fn()

vi.mock(import('@/src/services/api/product-tags'), async (importOriginal) => ({
  ...(await importOriginal()),
  productTagsSearch: (...args: unknown[]) => searchTags(...args),
  productTagsUpdateFreeTag: (...args: unknown[]) => updateFreeTag(...args),
}))

vi.mock(
  import('@/src/services/api/product-tag-categories'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    productTagCategoriesGetProductTagCategories: (...args: unknown[]) =>
      getCategories(...args),
    productTagCategoriesRenameTag: (...args: unknown[]) => renameTag(...args),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('product tag slices', () => {
  beforeEach(() => {
    searchTags.mockReset().mockResolvedValue([])
    getCategories.mockReset().mockResolvedValue([])
    updateFreeTag.mockReset()
    renameTag.mockReset()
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
})
