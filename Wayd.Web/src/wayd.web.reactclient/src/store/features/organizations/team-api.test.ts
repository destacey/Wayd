import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { teamApi } from './team-api'
import type { ApiResponseError } from '@/src/services/api-response-error'

const getActiveSprint = vi.fn()
const getOperatingModel = vi.fn()
const getOperatingModelAsOf = vi.fn()
const addTeamOfTeamsMembership = vi.fn()
const updateTeamOfTeamsMembership = vi.fn()
const removeTeamOfTeamsMembership = vi.fn()
const getTeamOfTeamsMemberships = vi.fn()
const getTeamList = vi.fn()
const getTeamOfTeamsList = vi.fn()
const createTeam = vi.fn()
const updateTeam = vi.fn()
const getTeamById = vi.fn()

vi.mock(import('@/src/services/api/teams'), async (importOriginal) => ({
  ...(await importOriginal()),
  teamsGetActiveSprint: (...args: unknown[]) => getActiveSprint(...args),
  teamsGetOperatingModel: (...args: unknown[]) => getOperatingModel(...args),
  teamsGetOperatingModelAsOf: (...args: unknown[]) =>
    getOperatingModelAsOf(...args),
  teamsGetList: (...args: unknown[]) => getTeamList(...args),
  teamsCreate: (...args: unknown[]) => createTeam(...args),
  teamsUpdate: (...args: unknown[]) => updateTeam(...args),
  teamsGetById: (...args: unknown[]) => getTeamById(...args),
}))

vi.mock(
  import('@/src/services/api/teams-of-teams'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    teamsOfTeamsAddTeamMembership: (...args: unknown[]) =>
      addTeamOfTeamsMembership(...args),
    teamsOfTeamsUpdateTeamMembership: (...args: unknown[]) =>
      updateTeamOfTeamsMembership(...args),
    teamsOfTeamsRemoveTeamMembership: (...args: unknown[]) =>
      removeTeamOfTeamsMembership(...args),
    teamsOfTeamsGetTeamMemberships: (...args: unknown[]) =>
      getTeamOfTeamsMemberships(...args),
    teamsOfTeamsGetList: (...args: unknown[]) => getTeamOfTeamsList(...args),
  }),
)

const problem = (status: number, detail?: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/organization/teams',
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

describe('teamApi', () => {
  beforeEach(() => {
    getActiveSprint.mockReset()
    getOperatingModel.mockReset()
    getOperatingModelAsOf.mockReset()
    addTeamOfTeamsMembership.mockReset()
    updateTeamOfTeamsMembership.mockReset()
    removeTeamOfTeamsMembership.mockReset()
    getTeamOfTeamsMemberships.mockReset().mockResolvedValue([])
    getTeamList.mockReset().mockResolvedValue([])
    getTeamOfTeamsList.mockReset().mockResolvedValue([])
    createTeam.mockReset()
    updateTeam.mockReset()
    getTeamById.mockReset()
  })

  describe('getActiveSprint', () => {
    it('returns the sprint the API answers with', async () => {
      // Arrange
      const sprint = { id: 'sprint-1', key: 12, name: 'Sprint 12' }
      getActiveSprint.mockResolvedValue(sprint)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.getActiveSprint.initiate('team-1'),
      )

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toEqual(sprint)
      expect(getActiveSprint).toHaveBeenCalledWith('team-1')
    })

    it('reads a 404 as the team having no active sprint', async () => {
      // Arrange
      getActiveSprint.mockRejectedValue(problem(404))
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.getActiveSprint.initiate('team-1'),
      )

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toBeNull()
    })

    it('keeps any other failure as an error', async () => {
      // Arrange
      const failure = problem(500)
      getActiveSprint.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.getActiveSprint.initiate('team-1'),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })
  })

  describe('getTeamOperatingModel', () => {
    it('reads a 404 as the team having no operating model', async () => {
      // Arrange
      getOperatingModel.mockRejectedValue(problem(404))
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.getTeamOperatingModel.initiate({
          teamId: 'team-1',
          operatingModelId: 'model-1',
        }),
      )

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toBeNull()
    })

    it('keeps any other failure as an error', async () => {
      // Arrange
      const failure = problem(500)
      getOperatingModel.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.getTeamOperatingModel.initiate({
          teamId: 'team-1',
          operatingModelId: 'model-1',
        }),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })
  })

  describe('getTeamOperatingModelAsOf', () => {
    it('reads a 404 as the team having no operating model in force', async () => {
      // Arrange
      getOperatingModelAsOf.mockRejectedValue(problem(404))
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.getTeamOperatingModelAsOf.initiate({
          teamId: 'team-1',
        }),
      )

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toBeNull()
    })

    it('keeps any other failure as an error', async () => {
      // Arrange
      const failure = problem(503)
      getOperatingModelAsOf.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.getTeamOperatingModelAsOf.initiate({
          teamId: 'team-1',
        }),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })
  })

  // The membership endpoints answer 204 with no body, which RTK Query rejects as a result.
  describe('team membership mutations', () => {
    it('createTeamMembership succeeds on an empty response', async () => {
      // Arrange
      addTeamOfTeamsMembership.mockResolvedValue(undefined)
      const store = createStore()
      const membership = {
        teamId: 'team-1',
        parentTeamId: 'parent-1',
        start: '2026-01-01',
      } as Parameters<
        typeof teamApi.endpoints.createTeamMembership.initiate
      >[0]['membership']

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.createTeamMembership.initiate({
          membership,
          teamType: 'Team of Teams',
        }),
      )

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toBeNull()
      expect(addTeamOfTeamsMembership).toHaveBeenCalledWith(
        'team-1',
        membership,
      )
    })

    it('updateTeamMembership succeeds on an empty response', async () => {
      // Arrange
      updateTeamOfTeamsMembership.mockResolvedValue(undefined)
      const store = createStore()
      const membership = {
        teamId: 'team-1',
        teamMembershipId: 'membership-1',
        start: '2026-01-01',
      } as Parameters<
        typeof teamApi.endpoints.updateTeamMembership.initiate
      >[0]['membership']

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.updateTeamMembership.initiate({
          membership,
          parentTeamId: 'parent-1',
          teamType: 'Team of Teams',
        }),
      )

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toBeNull()
    })

    it('deleteTeamMembership succeeds on an empty response', async () => {
      // Arrange
      removeTeamOfTeamsMembership.mockResolvedValue(undefined)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.deleteTeamMembership.initiate({
          teamMembershipId: 'membership-1',
          teamId: 'team-1',
          parentTeamId: 'parent-1',
          teamType: 'Team of Teams',
        }),
      )

      // Assert
      expect(result.error).toBeUndefined()
      expect(result.data).toBeNull()
      expect(removeTeamOfTeamsMembership).toHaveBeenCalledWith(
        'team-1',
        'membership-1',
      )
    })

    it('keeps a refused membership as an error', async () => {
      // Arrange
      const failure = problem(400, 'circular reference')
      addTeamOfTeamsMembership.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        teamApi.endpoints.createTeamMembership.initiate({
          membership: {
            teamId: 'team-1',
            parentTeamId: 'parent-1',
          } as Parameters<
            typeof teamApi.endpoints.createTeamMembership.initiate
          >[0]['membership'],
          teamType: 'Team of Teams',
        }),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })

    it.each([
      ['refetches the memberships after a change', undefined, 1],
      ['refetches nothing after a refusal', problem(422), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) addTeamOfTeamsMembership.mockRejectedValue(failure)
      else addTeamOfTeamsMembership.mockResolvedValue(undefined)
      const store = createStore()
      await store.dispatch(
        teamApi.endpoints.getTeamOfTeamsMemberships.initiate({
          teamId: 'team-1',
        }),
      )
      getTeamOfTeamsMemberships.mockClear()

      // Act
      await store.dispatch(
        teamApi.endpoints.createTeamMembership.initiate({
          membership: {
            teamId: 'team-1',
            parentTeamId: 'parent-1',
          } as Parameters<
            typeof teamApi.endpoints.createTeamMembership.initiate
          >[0]['membership'],
          teamType: 'Team of Teams',
        }),
      )
      await flush()

      // Assert
      expect(getTeamOfTeamsMemberships).toHaveBeenCalledTimes(refetches)
    })
  })

  describe('team changes', () => {
    type Store = ReturnType<typeof createStore>

    const create = (store: Store) =>
      store.dispatch(
        teamApi.endpoints.createTeam.initiate({
          type: 'Team',
          name: 'Atlas',
          code: 'ATL',
        } as Parameters<typeof teamApi.endpoints.createTeam.initiate>[0]),
      )

    const update = (store: Store) =>
      store.dispatch(
        teamApi.endpoints.updateTeam.initiate({
          type: 'Team',
          id: 'team-2',
          key: 2,
          name: 'Atlas',
        } as Parameters<typeof teamApi.endpoints.updateTeam.initiate>[0]),
      )

    it('returns what the create returned, without reading the team back', async () => {
      // Arrange
      createTeam.mockResolvedValue({ id: 'team-2', key: 2 })
      getTeamById.mockRejectedValue(problem(403))
      const store = createStore()

      // Act
      const result = await create(store)

      // Assert
      expect(result).toEqual({ data: { id: 'team-2', key: 2 } })
      expect(getTeamById).not.toHaveBeenCalled()
    })

    it('succeeds on an update without reading the team back', async () => {
      // Arrange
      updateTeam.mockResolvedValue(undefined)
      getTeamById.mockRejectedValue(problem(403))
      const store = createStore()

      // Act
      const result = await update(store)

      // Assert
      expect(result).toEqual({ data: null })
      expect(getTeamById).not.toHaveBeenCalled()
    })

    it.each<
      [string, () => void, (store: Store) => PromiseLike<unknown>, number]
    >([
      [
        'a create is saved',
        () => createTeam.mockResolvedValue({ id: 'team-2', key: 2 }),
        create,
        1,
      ],
      [
        'an update is saved',
        () => updateTeam.mockResolvedValue(undefined),
        update,
        1,
      ],
      [
        'a create fails with a 500',
        () => createTeam.mockRejectedValue(problem(500)),
        create,
        1,
      ],
      [
        'a create fails on the network',
        () => createTeam.mockRejectedValue(new TypeError('Failed to fetch')),
        create,
        1,
      ],
      [
        'a create is refused',
        () => createTeam.mockRejectedValue(problem(422)),
        create,
        0,
      ],
      [
        'an update is refused',
        () => updateTeam.mockRejectedValue(problem(403)),
        update,
        0,
      ],
    ])(
      'refetches the team list only when it may have changed: %s',
      async (_, arrangeWrite, change, refetches) => {
        // Arrange
        arrangeWrite()
        const store = createStore()
        await store.dispatch(teamApi.endpoints.getTeams.initiate(false))
        getTeamList.mockClear()

        // Act
        await change(store)
        await flush()

        // Assert
        expect(getTeamList).toHaveBeenCalledTimes(refetches)
      },
    )
  })
})
