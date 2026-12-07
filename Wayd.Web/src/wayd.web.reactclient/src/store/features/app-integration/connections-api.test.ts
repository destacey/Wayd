import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { azdoIntegrationApi } from './azdo-integration-api'
import { connectionsApi } from './connections-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getConnections = vi.fn()
const getConnection = vi.fn()
const getIdentities = vi.fn()
const getSyncRuns = vi.fn()
const updateConnection = vi.fn()
const deleteConnection = vi.fn()
const activateConnection = vi.fn()
const updateIdentity = vi.fn()
const runSync = vi.fn()
const getExistingWorkspaces = vi.fn()

// The generated connections client, so each endpoint's calls can be counted.
vi.mock(import('@/src/services/api/connections'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    connectionsGetConnections: (...args: unknown[]) => getConnections(...args),
    connectionsGetConnection: (...args: unknown[]) => getConnection(...args),
    connectionsGetConnectionIdentities: (...args: unknown[]) =>
      getIdentities(...args),
    connectionsGetSyncRuns: (...args: unknown[]) => getSyncRuns(...args),
    connectionsUpdateConnection: (...args: unknown[]) =>
      updateConnection(...args),
    connectionsDeleteConnection: (...args: unknown[]) =>
      deleteConnection(...args),
    connectionsActivateConnection: (...args: unknown[]) =>
      activateConnection(...args),
    connectionsUpdateConnectionIdentity: (...args: unknown[]) =>
      updateIdentity(...args),
    connectionsRunSync: (...args: unknown[]) => runSync(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/connections'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/connections')>),
}))

// Which projects of a connection already have a workspace, which names the
// connection holding each.
vi.mock(
  import('@/src/services/api/azure-dev-ops-connections'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      azureDevOpsConnectionsGetExistingWorkspaces: (...args: unknown[]) =>
        getExistingWorkspaces(...args),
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

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const connection = (id: string) => ({ id, name: id, isActive: true })

const azdoUpdate = (id: string) => ({
  $type: 'azure-devops-boards',
  id,
  name: 'Boards',
  organization: 'contoso',
})

describe('connectionsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getConnections.mockResolvedValue([connection('c-1')])
    getConnection.mockImplementation(async (id: string) => connection(id))
    getIdentities.mockResolvedValue([])
    getSyncRuns.mockResolvedValue([])
    getExistingWorkspaces.mockResolvedValue([])
  })

  const subscribeToExistingWorkspaces = async (
    store: ReturnType<typeof createStore>,
    ...connectionIds: string[]
  ) => {
    const subscriptions = connectionIds.map((connectionId) =>
      store.dispatch(
        azdoIntegrationApi.endpoints.getAzdoExistingWorkspaces.initiate(
          connectionId,
        ),
      ),
    )
    await Promise.all(subscriptions)
    getExistingWorkspaces.mockClear()
    return subscriptions
  }

  it('returns a failed load as the error, without logging it', async () => {
    // Arrange
    const failure = refused({ status: 500, detail: 'NullReferenceException' })
    getConnection.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()

    // Act
    const result = await store.dispatch(
      connectionsApi.endpoints.getConnection.initiate('c-1'),
    )

    // Assert
    expect(result.error).toEqual(failure)
    expect(consoleError).not.toHaveBeenCalled()
  })

  describe('updateConnection', () => {
    it.each([
      ['refetches the connection and the list after a save', null, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a 409', refused({ status: 409 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) updateConnection.mockRejectedValue(failure)
      else updateConnection.mockResolvedValue(null)
      const store = createStore()
      const list = store.dispatch(
        connectionsApi.endpoints.getConnections.initiate(false),
      )
      const detail = store.dispatch(
        connectionsApi.endpoints.getConnection.initiate('c-1'),
      )
      await Promise.all([list, detail])
      getConnections.mockClear()
      getConnection.mockClear()

      // Act
      await store.dispatch(
        connectionsApi.endpoints.updateConnection.initiate(azdoUpdate('c-1')),
      )
      await flush()

      // Assert
      expect(updateConnection).toHaveBeenCalledTimes(1)
      expect(getConnection).toHaveBeenCalledTimes(refetches)
      expect(getConnections).toHaveBeenCalledTimes(refetches)
      list.unsubscribe()
      detail.unsubscribe()
    })

    it("refetches the connection's identities, which follow its outside system", async () => {
      // Arrange
      updateConnection.mockResolvedValue(null)
      const store = createStore()
      const identities = store.dispatch(
        connectionsApi.endpoints.getConnectionIdentities.initiate({
          connectionId: 'c-1',
        }),
      )
      await identities
      getIdentities.mockClear()

      // Act
      await store.dispatch(
        connectionsApi.endpoints.updateConnection.initiate(azdoUpdate('c-1')),
      )
      await flush()

      // Assert
      expect(getIdentities).toHaveBeenCalledTimes(1)
      identities.unsubscribe()
    })

    it('refetches the existing workspaces of other connections, which name it as a holder', async () => {
      // Arrange
      updateConnection.mockResolvedValue(null)
      const store = createStore()
      const subscriptions = await subscribeToExistingWorkspaces(store, 'c-4')

      // Act
      await store.dispatch(
        connectionsApi.endpoints.updateConnection.initiate(azdoUpdate('c-1')),
      )
      await flush()

      // Assert
      expect(getExistingWorkspaces).toHaveBeenCalledWith('c-4')
      subscriptions.forEach((s) => s.unsubscribe())
    })
  })

  describe('deleteConnection', () => {
    it('refetches the list but not the deleted connection, whose page is still open', async () => {
      // Arrange
      deleteConnection.mockResolvedValue(null)
      const store = createStore()
      const list = store.dispatch(
        connectionsApi.endpoints.getConnections.initiate(true),
      )
      const detail = store.dispatch(
        connectionsApi.endpoints.getConnection.initiate('c-7'),
      )
      await Promise.all([list, detail])
      getConnections.mockClear()
      getConnection.mockClear()

      // Act
      await store.dispatch(
        connectionsApi.endpoints.deleteConnection.initiate('c-7'),
      )
      await flush()

      // Assert
      expect(getConnections).toHaveBeenCalledTimes(1)
      expect(getConnection).not.toHaveBeenCalled()
      list.unsubscribe()
      detail.unsubscribe()
    })

    it.each([
      ['after a delete', null, ['c-4']],
      ['not when refused', refused({ status: 400 }), []],
    ])(
      "refetches other connections' existing workspaces %s, never the deleted one's",
      async (_, failure, refetched) => {
        // Arrange
        if (failure) deleteConnection.mockRejectedValue(failure)
        else deleteConnection.mockResolvedValue(null)
        const store = createStore()
        const subscriptions = await subscribeToExistingWorkspaces(
          store,
          'c-7',
          'c-4',
        )

        // Act
        await store.dispatch(
          connectionsApi.endpoints.deleteConnection.initiate('c-7'),
        )
        await flush()

        // Assert
        expect(getExistingWorkspaces.mock.calls.map(([id]) => id)).toEqual(
          refetched,
        )
        subscriptions.forEach((s) => s.unsubscribe())
      },
    )
  })

  describe('activateConnection', () => {
    it.each([
      ['refetches the connection after activating it', null, 1],
      ['refetches nothing when refused', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) activateConnection.mockRejectedValue(failure)
      else activateConnection.mockResolvedValue(null)
      const store = createStore()
      const changed = store.dispatch(
        connectionsApi.endpoints.getConnection.initiate('c-2'),
      )
      const other = store.dispatch(
        connectionsApi.endpoints.getConnection.initiate('c-9'),
      )
      // The list without disabled connections, which activating adds to.
      const list = store.dispatch(
        connectionsApi.endpoints.getConnections.initiate(false),
      )
      await Promise.all([changed, other, list])
      getConnection.mockClear()
      getConnections.mockClear()

      // Act
      await store.dispatch(
        connectionsApi.endpoints.activateConnection.initiate('c-2'),
      )
      await flush()

      // Assert
      expect(getConnection).toHaveBeenCalledTimes(refetches)
      if (refetches) expect(getConnection).toHaveBeenCalledWith('c-2')
      expect(getConnections).toHaveBeenCalledTimes(refetches)
      changed.unsubscribe()
      other.unsubscribe()
      list.unsubscribe()
    })
  })

  describe('updateConnectionIdentity', () => {
    it('refetches the identities of every connection, which share them through their outside system', async () => {
      // Arrange
      updateIdentity.mockResolvedValue(null)
      const store = createStore()
      const own = store.dispatch(
        connectionsApi.endpoints.getConnectionIdentities.initiate({
          connectionId: 'c-1',
        }),
      )
      const sibling = store.dispatch(
        connectionsApi.endpoints.getConnectionIdentities.initiate({
          connectionId: 'c-4',
          unmappedOnly: true,
        }),
      )
      await Promise.all([own, sibling])
      getIdentities.mockClear()

      // Act
      await store.dispatch(
        connectionsApi.endpoints.updateConnectionIdentity.initiate({
          connectionId: 'c-1',
          mappingId: 'm-3',
          action: 'Map',
          employeeId: 'e-5',
        }),
      )
      await flush()

      // Assert
      expect(getIdentities).toHaveBeenCalledWith('c-4', { unmappedOnly: true })
      expect(getIdentities).toHaveBeenCalledTimes(2)
      own.unsubscribe()
      sibling.unsubscribe()
    })

    it('refetches nothing when refused', async () => {
      // Arrange
      updateIdentity.mockRejectedValue(refused({ status: 400 }))
      const store = createStore()
      const identities = store.dispatch(
        connectionsApi.endpoints.getConnectionIdentities.initiate({
          connectionId: 'c-1',
        }),
      )
      await identities
      getIdentities.mockClear()

      // Act
      await store.dispatch(
        connectionsApi.endpoints.updateConnectionIdentity.initiate({
          connectionId: 'c-1',
          mappingId: 'm-3',
          action: 'Ignore',
        }),
      )
      await flush()

      // Assert
      expect(getIdentities).not.toHaveBeenCalled()
      identities.unsubscribe()
    })
  })

  describe('runSync', () => {
    it('refetches nothing, since it only queues the sync', async () => {
      // Arrange
      runSync.mockResolvedValue(null)
      const store = createStore()
      const runs = store.dispatch(
        connectionsApi.endpoints.getSyncRuns.initiate({ connectionId: 'c-1' }),
      )
      await runs
      getSyncRuns.mockClear()

      // Act
      await store.dispatch(
        connectionsApi.endpoints.runSync.initiate({ connectionId: 'c-1' }),
      )
      await flush()
      const afterSync = getSyncRuns.mock.calls.length
      store.dispatch(
        apiSlice.util.invalidateTags([{ type: QueryTags.SyncRun, id: 'c-1' }]),
      )
      await flush()

      // Assert — the history is subscribed and refetches when invalidated.
      expect(afterSync).toBe(0)
      expect(getSyncRuns).toHaveBeenCalledTimes(1)
      runs.unsubscribe()
    })
  })
})
