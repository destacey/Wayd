import { configureStore } from '@reduxjs/toolkit'
import { refused } from '@/src/services/api-response-error-test-utils'
import { apiSlice } from '../apiSlice'
import { authProvidersApi } from './auth-providers-api'

const call = vi.fn()

// The generated call is the boundary; no request leaves the test.
vi.mock(import('@/src/services/api/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  authGetProviders: (...args: unknown[]) => call(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

describe('authProvidersApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('loads the sign-in providers', async () => {
    // Arrange
    call.mockResolvedValue({ providers: [] })
    const store = createStore()

    // Act
    const result = await store.dispatch(
      authProvidersApi.endpoints.getAuthProviders.initiate(),
    )

    // Assert
    expect(call).toHaveBeenCalledWith()
    expect(result.data).toEqual({ providers: [] })
  })

  it('hands a failure on as the error, unchanged, and leaves logging to the transport', async () => {
    // Arrange
    const consoleError = vi.spyOn(console, 'error')
    const error = refused({ status: 500, detail: 'Down.' })
    call.mockRejectedValue(error)
    const store = createStore()

    // Act
    const result = await store.dispatch(
      authProvidersApi.endpoints.getAuthProviders.initiate(),
    )

    // Assert
    expect(result.error).toEqual(error)
    expect(result.data).toBeUndefined()
    expect(consoleError).not.toHaveBeenCalled()
  })
})
