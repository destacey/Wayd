import { configureStore } from '@reduxjs/toolkit'
import { refused } from '@/src/services/api-response-error-test-utils'
import { apiSlice } from '../apiSlice'
import { healthChecksApi } from './health-checks-api'

const call = vi.fn()

// The generated call is the boundary; no request leaves the test.
vi.mock(import('@/src/services/api/health-checks'), async (importOriginal) => ({
  ...(await importOriginal()),
  healthChecksGetStatuses: (...args: unknown[]) => call(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

describe('healthChecksApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('loads the health statuses', async () => {
    // Arrange
    call.mockResolvedValue([{ id: 1, name: 'Healthy' }])
    const store = createStore()

    // Act
    const result = await store.dispatch(
      healthChecksApi.endpoints.getHealthStatuses.initiate(),
    )

    // Assert
    expect(call).toHaveBeenCalledWith()
    expect(result.data).toEqual([{ id: 1, name: 'Healthy' }])
  })

  it('hands a failure on as the error, unchanged, and leaves logging to the transport', async () => {
    // Arrange
    const consoleError = vi.spyOn(console, 'error')
    const error = refused({ status: 500, detail: 'Down.' })
    call.mockRejectedValue(error)
    const store = createStore()

    // Act
    const result = await store.dispatch(
      healthChecksApi.endpoints.getHealthStatuses.initiate(),
    )

    // Assert
    expect(result.error).toEqual(error)
    expect(result.data).toBeUndefined()
    expect(consoleError).not.toHaveBeenCalled()
  })
})
