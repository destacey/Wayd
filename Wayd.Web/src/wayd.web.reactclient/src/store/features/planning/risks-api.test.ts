import { configureStore } from '@reduxjs/toolkit'
import type { Mock } from 'vitest'
import { refused } from '@/src/services/api-response-error-test-utils'
import type {
  CreateRiskRequest,
  UpdateRiskRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { teamApi } from '../organizations/team-api'
import { risksApi } from './risks-api'

const createRisk = vi.fn()
const updateRisk = vi.fn()
const deleteRisk = vi.fn()
const getTeamRisks = vi.fn()
const getTeamOfTeamsRisks = vi.fn()

vi.mock(import('@/src/services/api/risks'), async (importOriginal) => ({
  ...(await importOriginal()),
  risksCreate: (...args: unknown[]) => createRisk(...args),
  risksUpdate: (...args: unknown[]) => updateRisk(...args),
  risksDelete: (...args: unknown[]) => deleteRisk(...args),
}))

vi.mock(import('@/src/services/api/teams'), async (importOriginal) => ({
  ...(await importOriginal()),
  teamsGetRisks: (...args: unknown[]) => getTeamRisks(...args),
}))

vi.mock(
  import('@/src/services/api/teams-of-teams'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    teamsOfTeamsGetRisks: (...args: unknown[]) => getTeamOfTeamsRisks(...args),
  }),
)

const RISK_ID = '11111111-1111-1111-1111-111111111111'

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

type Store = ReturnType<typeof createStore>

/**
 * A store holding a loaded team risk list and team of teams risk list, with
 * the load calls cleared so a test counts only the refetches.
 */
const storeWithTeamRiskLists = async (): Promise<Store> => {
  const store = createStore()
  await Promise.all([
    store.dispatch(teamApi.endpoints.getTeamRisks.initiate({ id: 'team-1' })),
    store.dispatch(
      teamApi.endpoints.getTeamOfTeamsRisks.initiate({ id: 'tot-1' }),
    ),
  ])
  getTeamRisks.mockClear()
  getTeamOfTeamsRisks.mockClear()
  return store
}

/** Every risk mutation, each changing what a team's risk list shows. */
const mutations: {
  name: string
  call: Mock
  run: (store: Store) => Promise<unknown>
}[] = [
  {
    name: 'createRisk',
    call: createRisk,
    run: (store) =>
      store.dispatch(
        risksApi.endpoints.createRisk.initiate({} as CreateRiskRequest),
      ),
  },
  {
    name: 'updateRisk',
    call: updateRisk,
    run: (store) =>
      store.dispatch(
        risksApi.endpoints.updateRisk.initiate({
          request: { riskId: RISK_ID } as UpdateRiskRequest,
          cacheKey: 42,
        }),
      ),
  },
  {
    name: 'deleteRisk',
    call: deleteRisk,
    run: (store) =>
      store.dispatch(risksApi.endpoints.deleteRisk.initiate(RISK_ID)),
  },
]

describe('risksApi', () => {
  beforeEach(() => {
    createRisk.mockReset().mockResolvedValue({ id: RISK_ID, key: 42 })
    updateRisk.mockReset().mockResolvedValue(null)
    deleteRisk.mockReset().mockResolvedValue(null)
    getTeamRisks.mockReset().mockResolvedValue([])
    getTeamOfTeamsRisks.mockReset().mockResolvedValue([])
  })

  describe.each(mutations)('$name', ({ call, run }) => {
    it("refetches the team and team of teams risk lists, which show the risk's change", async () => {
      // Arrange
      const store = await storeWithTeamRiskLists()

      // Act
      await run(store)
      await flush()

      // Assert
      expect(getTeamRisks).toHaveBeenCalledTimes(1)
      expect(getTeamOfTeamsRisks).toHaveBeenCalledTimes(1)
    })

    it('refetches the team risk lists after a server error, which may have saved the change', async () => {
      // Arrange
      call.mockRejectedValue(refused({ status: 500 }))
      const store = await storeWithTeamRiskLists()

      // Act
      await run(store)
      await flush()

      // Assert
      expect(getTeamRisks).toHaveBeenCalledTimes(1)
      expect(getTeamOfTeamsRisks).toHaveBeenCalledTimes(1)
    })

    it('leaves the team risk lists alone when the server refuses the change', async () => {
      // Arrange
      call.mockRejectedValue(refused({ status: 422 }))
      const store = await storeWithTeamRiskLists()

      // Act
      await run(store)
      await flush()

      // Assert
      expect(getTeamRisks).not.toHaveBeenCalled()
      expect(getTeamOfTeamsRisks).not.toHaveBeenCalled()
    })
  })
})
