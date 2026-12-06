import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { workProcessApi } from './work-process-api'
import type { ApiResponseError } from '@/src/services/api-response-error'
import type { WorkProcessDto } from '@/src/services/api/wayd.schemas'

const getWorkProcess = vi.fn()
const activateWorkProcess = vi.fn()
const deactivateWorkProcess = vi.fn()

vi.mock(
  import('@/src/services/api/work-processes'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    workProcessesGet: (...args: unknown[]) => getWorkProcess(...args),
    workProcessesActivate: (...args: unknown[]) => activateWorkProcess(...args),
    workProcessesDeactivate: (...args: unknown[]) =>
      deactivateWorkProcess(...args),
  }),
)

const problem = (status: number, detail?: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/work-processes',
  headers: {},
  detail,
})

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const workProcess = { id: 'wp-1', key: 7 } as WorkProcessDto

describe('workProcessApi', () => {
  beforeEach(() => {
    getWorkProcess.mockReset()
    activateWorkProcess.mockReset()
    deactivateWorkProcess.mockReset()
  })

  describe('getWorkProcess', () => {
    it('returns the work process the API answers with', async () => {
      // Arrange
      getWorkProcess.mockResolvedValue(workProcess)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        workProcessApi.endpoints.getWorkProcess.initiate('7'),
      )

      // Assert
      expect(result.data).toEqual(workProcess)
    })

    it('reads a 404 as no work process', async () => {
      // Arrange
      getWorkProcess.mockRejectedValue(problem(404))
      const store = createStore()

      // Act
      const result = await store.dispatch(
        workProcessApi.endpoints.getWorkProcess.initiate('7'),
      )

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toBeNull()
    })

    it('keeps any other failure as an error', async () => {
      // Arrange
      const failure = problem(500)
      getWorkProcess.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        workProcessApi.endpoints.getWorkProcess.initiate('7'),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })
  })

  describe('changeWorkProcessIsActive', () => {
    it.each([
      [true, activateWorkProcess, deactivateWorkProcess],
      [false, deactivateWorkProcess, activateWorkProcess],
    ])(
      'with isActive %s calls only the matching endpoint',
      async (isActive, called, notCalled) => {
        // Arrange
        called.mockResolvedValue(null)
        const store = createStore()

        // Act
        const result = await store.dispatch(
          workProcessApi.endpoints.changeWorkProcessIsActive.initiate({
            id: 'wp-1',
            isActive,
          }),
        )

        // Assert
        expect(result.data).toBeNull()
        expect(called).toHaveBeenCalledWith('wp-1')
        expect(notCalled).not.toHaveBeenCalled()
      },
    )

    it('keeps a refused change as an error', async () => {
      // Arrange
      const failure = problem(400, 'The work process is in use.')
      deactivateWorkProcess.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        workProcessApi.endpoints.changeWorkProcessIsActive.initiate({
          id: 'wp-1',
          isActive: false,
        }),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })

    it.each([
      ['refetches the work process after a change', undefined, 1],
      ['refetches nothing after a refusal', problem(400), 0],
      ['refetches after a server failure', problem(500), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) deactivateWorkProcess.mockRejectedValue(failure)
      else deactivateWorkProcess.mockResolvedValue(null)
      getWorkProcess.mockResolvedValue(workProcess)
      const store = createStore()
      // The page reads it by key; the change names it by id.
      await store.dispatch(
        workProcessApi.endpoints.getWorkProcess.initiate('7'),
      )
      getWorkProcess.mockClear()

      // Act
      await store.dispatch(
        workProcessApi.endpoints.changeWorkProcessIsActive.initiate({
          id: 'wp-1',
          isActive: false,
        }),
      )
      await flush()

      // Assert
      expect(getWorkProcess).toHaveBeenCalledTimes(refetches)
    })
  })
})
