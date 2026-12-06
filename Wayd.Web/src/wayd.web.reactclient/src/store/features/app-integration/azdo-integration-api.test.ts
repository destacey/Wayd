import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { workspaceApi } from '../work-management/workspace-api'
import { workProcessApi } from '../work-management/work-process-api'
import { azdoIntegrationApi } from './azdo-integration-api'
import { connectionsApi } from './connections-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getExistingWorkspaces = vi.fn()
const getTeams = vi.fn()
const initWorkspace = vi.fn()
const takeOver = vi.fn()
const adopt = vi.fn()
const syncOrganization = vi.fn()
const getActivities = vi.fn()
const mapTeams = vi.fn()
const setWorkspaceSync = vi.fn()
const testConfig = vi.fn()
const getConnection = vi.fn()
const getWorkspaces = vi.fn()
const getWorkProcesses = vi.fn()

// The generated Azure DevOps client, so each endpoint's calls can be counted.
vi.mock(
  import('@/src/services/api/azure-dev-ops-connections'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      azureDevOpsConnectionsGetExistingWorkspaces: (...args: unknown[]) =>
        getExistingWorkspaces(...args),
      azureDevOpsConnectionsGetConnectionTeams: (...args: unknown[]) =>
        getTeams(...args),
      azureDevOpsConnectionsInitWorkspaceIntegration: (...args: unknown[]) =>
        initWorkspace(...args),
      azureDevOpsConnectionsTakeOverWorkspace: (...args: unknown[]) =>
        takeOver(...args),
      azureDevOpsConnectionsAdoptWorkspace: (...args: unknown[]) =>
        adopt(...args),
      azureDevOpsConnectionsSyncOrganizationConfiguration: (
        ...args: unknown[]
      ) => syncOrganization(...args),
      azureDevOpsConnectionsMapConnectionTeams: (...args: unknown[]) =>
        mapTeams(...args),
      azureDevOpsConnectionsSetWorkspaceSync: (...args: unknown[]) =>
        setWorkspaceSync(...args),
      azureDevOpsConnectionsTestConfig: (...args: unknown[]) =>
        testConfig(...args),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/services/api/azure-dev-ops-connections'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/services/api/azure-dev-ops-connections')
    >),
  }),
)

// The connection's own record and activity, which these changes refetch.
vi.mock(import('@/src/services/api/connections'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    connectionsGetConnection: (...args: unknown[]) => getConnection(...args),
    connectionsGetActivities: (...args: unknown[]) => getActivities(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/connections'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/connections')>),
}))

// The Work Management workspace list a project's setup changes.
vi.mock(import('@/src/services/api/workspaces'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    workspacesGetList: (...args: unknown[]) => getWorkspaces(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/workspaces'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/workspaces')>),
}))

// The work process list a project's setup may add to.
vi.mock(
  import('@/src/services/api/work-processes'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      workProcessesGetList: (...args: unknown[]) => getWorkProcesses(...args),
    } satisfies Partial<
      Record<keyof typeof import('@/src/services/api/work-processes'), unknown>
    > as unknown as Partial<
      typeof import('@/src/services/api/work-processes')
    >),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

/** Subscribes to a connection's record, its existing workspaces and its teams. */
const subscribeToConnection = async (
  store: ReturnType<typeof createStore>,
  connectionId: string,
) => {
  const subscriptions = [
    store.dispatch(
      connectionsApi.endpoints.getConnection.initiate(connectionId),
    ),
    store.dispatch(
      azdoIntegrationApi.endpoints.getAzdoExistingWorkspaces.initiate(
        connectionId,
      ),
    ),
    store.dispatch(
      azdoIntegrationApi.endpoints.getAzdoConnectionTeams.initiate({
        connectionId,
        workspaceId: null,
      }),
    ),
  ]
  await Promise.all(subscriptions)
  return subscriptions
}

const clearCalls = () =>
  [
    getConnection,
    getExistingWorkspaces,
    getTeams,
    getWorkspaces,
    getWorkProcesses,
    getActivities,
  ].forEach((fn) => fn.mockClear())

describe('azdoIntegrationApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getConnection.mockImplementation(async (id: string) => ({ id, name: id }))
    getExistingWorkspaces.mockResolvedValue([])
    getTeams.mockResolvedValue([])
    getWorkspaces.mockResolvedValue([])
    getWorkProcesses.mockResolvedValue([])
    getActivities.mockResolvedValue({ items: [], totalCount: 0 })
  })

  describe('syncAzdoConnectionOrganization', () => {
    it.each([
      ['after a refresh', null],
      // An older connection is linked to its organization in a save of its
      // own before the refresh can fail.
      ['after a refusal', refused({ status: 400, detail: 'Token expired.' })],
    ])('refetches the connection and the workspaces %s', async (_, failure) => {
      // Arrange
      if (failure) syncOrganization.mockRejectedValue(failure)
      else syncOrganization.mockResolvedValue(null)
      const store = createStore()
      const subscriptions = [
        ...(await subscribeToConnection(store, 'c-2')),
        store.dispatch(workspaceApi.endpoints.getWorkspaces.initiate(false)),
      ]
      await Promise.all(subscriptions)
      clearCalls()

      // Act
      await store.dispatch(
        azdoIntegrationApi.endpoints.syncAzdoConnectionOrganization.initiate(
          'c-2',
        ),
      )
      await flush()

      // Assert
      expect(getConnection).toHaveBeenCalledWith('c-2')
      expect(getExistingWorkspaces).toHaveBeenCalledWith('c-2')
      expect(getTeams).toHaveBeenCalledTimes(1)
      expect(getWorkspaces).toHaveBeenCalledTimes(1)
      subscriptions.forEach((s) => s.unsubscribe())
    })
  })

  describe('initAzdoConnectionWorkspace', () => {
    it.each([
      ['after a setup', null],
      // The server refreshes the organization and may create the work process
      // before it refuses.
      ['after a refusal', refused({ status: 400, detail: 'Key in use.' })],
    ])(
      'refetches the connection, workspaces and work processes %s',
      async (_, failure) => {
        // Arrange
        if (failure) initWorkspace.mockRejectedValue(failure)
        else initWorkspace.mockResolvedValue(null)
        const store = createStore()
        const subscriptions = [
          ...(await subscribeToConnection(store, 'c-1')),
          store.dispatch(workspaceApi.endpoints.getWorkspaces.initiate(false)),
          store.dispatch(
            workProcessApi.endpoints.getWorkProcesses.initiate(false),
          ),
        ]
        await Promise.all(subscriptions)
        clearCalls()

        // Act
        await store.dispatch(
          azdoIntegrationApi.endpoints.initAzdoConnectionWorkspace.initiate({
            id: 'c-1',
            externalId: 'p-8',
            workspaceKey: 'APP',
            workspaceName: 'App',
          }),
        )
        await flush()

        // Assert
        expect(getConnection).toHaveBeenCalledTimes(1)
        expect(getExistingWorkspaces).toHaveBeenCalledTimes(1)
        expect(getTeams).toHaveBeenCalledTimes(1)
        expect(getWorkspaces).toHaveBeenCalledTimes(1)
        expect(getWorkProcesses).toHaveBeenCalledTimes(1)
        subscriptions.forEach((s) => s.unsubscribe())
      },
    )
  })

  describe('takeOverAzdoWorkspace', () => {
    it.each([
      ['after a take over', null],
      ['even when refused', refused({ status: 400, detail: 'Released.' })],
    ])(
      'refetches both connections and their activity %s',
      async (_, failure) => {
        // Arrange
        if (failure) takeOver.mockRejectedValue(failure)
        else takeOver.mockResolvedValue(null)
        const store = createStore()
        const activity = store.dispatch(
          connectionsApi.endpoints.getConnectionActivities.initiate({
            idOrKey: 'c-5',
          }),
        )
        const subscriptions = [
          ...(await subscribeToConnection(store, 'c-1')),
          ...(await subscribeToConnection(store, 'c-5')),
          activity,
        ]
        await activity
        clearCalls()

        // Act
        await store.dispatch(
          azdoIntegrationApi.endpoints.takeOverAzdoWorkspace.initiate({
            connectionId: 'c-1',
            workspaceExternalId: 'p-8',
          }),
        )
        await flush()

        // Assert
        expect(getConnection).toHaveBeenCalledWith('c-1')
        expect(getConnection).toHaveBeenCalledWith('c-5')
        expect(getExistingWorkspaces).toHaveBeenCalledWith('c-5')
        expect(getActivities).toHaveBeenCalledTimes(1)
        subscriptions.forEach((s) => s.unsubscribe())
      },
    )
  })

  describe('adoptAzdoWorkspace', () => {
    it('refetches the connection and the workspaces, even when refused', async () => {
      // Arrange
      adopt.mockRejectedValue(refused({ status: 400, detail: 'Not released.' }))
      const store = createStore()
      const subscriptions = [
        ...(await subscribeToConnection(store, 'c-3')),
        store.dispatch(workspaceApi.endpoints.getWorkspaces.initiate(false)),
      ]
      await Promise.all(subscriptions)
      clearCalls()

      // Act
      await store.dispatch(
        azdoIntegrationApi.endpoints.adoptAzdoWorkspace.initiate({
          connectionId: 'c-3',
          workspaceExternalId: 'p-6',
        }),
      )
      await flush()

      // Assert
      expect(getConnection).toHaveBeenCalledWith('c-3')
      expect(getExistingWorkspaces).toHaveBeenCalledWith('c-3')
      expect(getWorkspaces).toHaveBeenCalledTimes(1)
      subscriptions.forEach((s) => s.unsubscribe())
    })
  })

  describe('mapAzdoConnectionTeams', () => {
    it.each([
      ['refetches its teams and record after a save', null, 1],
      ['refetches nothing when refused', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) mapTeams.mockRejectedValue(failure)
      else mapTeams.mockResolvedValue(null)
      const store = createStore()
      const subscriptions = [
        ...(await subscribeToConnection(store, 'c-1')),
        ...(await subscribeToConnection(store, 'c-6')),
      ]
      clearCalls()

      // Act
      await store.dispatch(
        azdoIntegrationApi.endpoints.mapAzdoConnectionTeams.initiate({
          connectionId: 'c-1',
          teamMappings: [],
        }),
      )
      await flush()

      // Assert — the other connection's teams are left alone.
      expect(getTeams).toHaveBeenCalledTimes(refetches)
      expect(getConnection).toHaveBeenCalledTimes(refetches)
      if (refetches) {
        expect(getTeams).toHaveBeenCalledWith('c-1', { workspaceId: undefined })
        expect(getConnection).toHaveBeenCalledWith('c-1')
      }
      subscriptions.forEach((s) => s.unsubscribe())
    })
  })

  describe('setAzdoWorkspaceSync', () => {
    it.each([
      ['refetches the connection after a change', null, 1],
      ['refetches nothing when refused', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) setWorkspaceSync.mockRejectedValue(failure)
      else setWorkspaceSync.mockResolvedValue(null)
      const store = createStore()
      const subscriptions = await subscribeToConnection(store, 'c-3')
      clearCalls()

      // Act
      await store.dispatch(
        azdoIntegrationApi.endpoints.setAzdoWorkspaceSync.initiate({
          connectionId: 'c-3',
          workspaceExternalId: 'p-2',
          isEnabled: false,
        }),
      )
      await flush()

      // Assert — which projects have a workspace is unchanged.
      expect(getConnection).toHaveBeenCalledTimes(refetches)
      expect(getExistingWorkspaces).not.toHaveBeenCalled()
      subscriptions.forEach((s) => s.unsubscribe())
    })
  })

  describe('testAzdoConfiguration', () => {
    it('refetches nothing, since it saves nothing', async () => {
      // Arrange
      testConfig.mockResolvedValue(null)
      const store = createStore()
      const subscriptions = await subscribeToConnection(store, 'c-1')
      clearCalls()

      // Act
      await store.dispatch(
        azdoIntegrationApi.endpoints.testAzdoConfiguration.initiate({
          organization: 'contoso',
          personalAccessToken: 'FAKE-PAT-NOT-REAL',
        }),
      )
      await flush()
      const afterTest = getConnection.mock.calls.length
      store.dispatch(
        apiSlice.util.invalidateTags([
          { type: QueryTags.ConnectionDetail, id: 'c-1' },
        ]),
      )
      await flush()

      // Assert — the record is subscribed and refetches when invalidated.
      expect(afterTest).toBe(0)
      expect(getConnection).toHaveBeenCalledTimes(1)
      subscriptions.forEach((s) => s.unsubscribe())
    })
  })
})
