import { configureStore } from '@reduxjs/toolkit'
import type { ApiResponseError } from '@/src/services/api-fetch'
import { JsonPatchOperationType } from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { isSerializableOrError } from '../from-api'
import { projectTasksApi } from './project-tasks-api'

const patchProjectTask = vi.fn()

vi.mock(import('@/src/services/api/project-tasks'), async (importOriginal) => ({
  ...(await importOriginal()),
  projectTasksPatchProjectTask: (...args: unknown[]) =>
    patchProjectTask(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) =>
      getDefault({
        serializableCheck: { isSerializable: isSerializableOrError },
      }).concat(apiSlice.middleware),
  })

const operations = [
  { op: JsonPatchOperationType.replace, path: '/Name', value: 'Design' },
]

const patch = () =>
  projectTasksApi.endpoints.patchProjectTask.initiate({
    projectIdOrKey: 'APOLLO',
    taskId: 't-1',
    patchOperations: operations,
    cacheKey: 't-1',
  })

describe('projectTasksApi', () => {
  beforeEach(() => {
    patchProjectTask.mockReset()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  describe('patchProjectTask', () => {
    it('sends the operations through the generated client', async () => {
      // Arrange
      patchProjectTask.mockResolvedValue(null)
      const store = createStore()

      // Act
      const result = await store.dispatch(patch())

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toBeNull()
      expect(patchProjectTask).toHaveBeenCalledWith('APOLLO', 't-1', operations)
    })

    it('returns what the client threw, where the grid reads its errors', async () => {
      // Arrange
      const problem: ApiResponseError = {
        kind: 'api-response',
        status: 422,
        url: '/api/ppm/projects/APOLLO/tasks/t-1',
        headers: {},
        errors: { Name: ['Name is required.'] },
      }
      patchProjectTask.mockRejectedValue(problem)
      const store = createStore()

      // Act
      const result = await store.dispatch(patch())

      // Assert
      expect(result.error).toBe(problem)
    })

    it('returns a network failure as thrown, which the store accepts', async () => {
      // Arrange
      // fetch rejects with a TypeError when it cannot reach the server.
      const failure = new TypeError('Network Error')
      patchProjectTask.mockRejectedValue(failure)
      const consoleError = vi.spyOn(console, 'error')
      const store = createStore()

      // Act
      const result = await store.dispatch(patch())

      // Assert
      expect(result.error).toBe(failure)
      expect(consoleError).not.toHaveBeenCalled()
    })
  })
})
