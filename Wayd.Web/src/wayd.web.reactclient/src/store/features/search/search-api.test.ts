import { configureStore } from '@reduxjs/toolkit'
import { refused } from '@/src/services/api-response-error-test-utils'
import { apiSlice } from '../apiSlice'
import { searchApi } from './search-api'

const call = vi.fn()

// The generated call is the boundary; no request leaves the test.
vi.mock(import('@/src/services/api/search'), async (importOriginal) => ({
  ...(await importOriginal()),
  searchSearch: (...args: unknown[]) => call(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

describe('searchApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('searches with the term and the per-category limit', async () => {
    // Arrange
    call.mockResolvedValue({ categories: [] })
    const store = createStore()

    // Act
    const result = await store.dispatch(
      searchApi.endpoints.globalSearch.initiate({
        query: 'apollo',
        maxResultsPerCategory: 5,
      }),
    )

    // Assert
    expect(call).toHaveBeenCalledWith({
      query: 'apollo',
      maxResultsPerCategory: 5,
    })
    expect(result.data).toEqual({ categories: [] })
  })

  it('hands a failure on as the error, unchanged, and leaves logging to the transport', async () => {
    // Arrange
    const consoleError = vi.spyOn(console, 'error')
    const error = refused({ status: 500, detail: 'Down.' })
    call.mockRejectedValue(error)
    const store = createStore()

    // Act
    const result = await store.dispatch(
      searchApi.endpoints.globalSearch.initiate({
        query: 'apollo',
        maxResultsPerCategory: 5,
      }),
    )

    // Assert
    expect(result.error).toEqual(error)
    expect(result.data).toBeUndefined()
    expect(consoleError).not.toHaveBeenCalled()
  })
})
