import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { sprintsApi } from './sprints-api'
import type { ApiResponseError } from '@/src/services/api-response-error'
import type { SprintDetailsDto } from '@/src/services/api/wayd.schemas'

const getSprint = vi.fn()
const startSprint = vi.fn()
const setSprintTeamDaysOff = vi.fn()

vi.mock(import('@/src/services/api/sprints'), async (importOriginal) => ({
  ...(await importOriginal()),
  sprintsGetSprint: (...args: unknown[]) => getSprint(...args),
  sprintsStart: (...args: unknown[]) => startSprint(...args),
  sprintsSetTeamDaysOff: (...args: unknown[]) => setSprintTeamDaysOff(...args),
}))

const problem = (status: number, detail?: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/sprints',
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

const sprint = { id: 'sprint-1', key: 12 } as SprintDetailsDto

describe('sprintsApi', () => {
  beforeEach(() => {
    getSprint.mockReset().mockResolvedValue(sprint)
    startSprint.mockReset()
    setSprintTeamDaysOff.mockReset()
  })

  describe('startSprint', () => {
    it('keeps a refused start as an error', async () => {
      // Arrange
      const failure = problem(400, 'Another sprint is still open.')
      startSprint.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        sprintsApi.endpoints.startSprint.initiate({ id: 'sprint-1', key: 12 }),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })

    it.each([
      ['refetches the sprint after a start', undefined, 1],
      ['refetches nothing after a refusal', problem(400), 0],
      ['refetches nothing after a validation failure', problem(422), 0],
      ['refetches after a conflict', problem(409), 1],
      ['refetches after a server failure', problem(500), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) startSprint.mockRejectedValue(failure)
      else startSprint.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(sprintsApi.endpoints.getSprint.initiate(12))
      getSprint.mockClear()

      // Act
      await store.dispatch(
        sprintsApi.endpoints.startSprint.initiate({ id: 'sprint-1', key: 12 }),
      )
      await flush()

      // Assert
      expect(getSprint).toHaveBeenCalledTimes(refetches)
    })
  })

  describe('setSprintTeamDaysOff', () => {
    it.each([
      ['refetches the sprint after a change', undefined, 1],
      ['refetches nothing after a refusal', problem(422), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) setSprintTeamDaysOff.mockRejectedValue(failure)
      else setSprintTeamDaysOff.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(sprintsApi.endpoints.getSprint.initiate(12))
      getSprint.mockClear()

      // Act
      await store.dispatch(
        sprintsApi.endpoints.setSprintTeamDaysOff.initiate({
          id: 'sprint-1',
          key: 12,
          teamDaysOff: [],
        }),
      )
      await flush()

      // Assert
      expect(getSprint).toHaveBeenCalledTimes(refetches)
    })
  })
})
