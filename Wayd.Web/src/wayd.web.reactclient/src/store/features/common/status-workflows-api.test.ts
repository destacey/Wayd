import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { statusWorkflowsApi } from './status-workflows-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getWorkflow = vi.fn()
const getWorkflows = vi.fn()
const publish = vi.fn()
const addStatus = vi.fn()

// The generated status workflows client, so each endpoint's calls can be counted.
vi.mock(
  import('@/src/services/api/status-workflows'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      statusWorkflowsGetStatusWorkflow: (...args: unknown[]) =>
        getWorkflow(...args),
      statusWorkflowsGetStatusWorkflows: (...args: unknown[]) =>
        getWorkflows(...args),
      statusWorkflowsPublish: (...args: unknown[]) => publish(...args),
      statusWorkflowsAddStatus: (...args: unknown[]) => addStatus(...args),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/services/api/status-workflows'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/services/api/status-workflows')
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

const workflow = (id: string) => ({ id, key: 7, name: 'Intake' })

describe('statusWorkflowsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getWorkflow.mockImplementation(async () => workflow('w-1'))
    getWorkflows.mockResolvedValue([workflow('w-1')])
  })

  it('returns a failed load as the error, without logging it', async () => {
    // Arrange
    const failure = refused({ status: 500, detail: 'NullReferenceException' })
    getWorkflow.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()

    // Act
    const result = await store.dispatch(
      statusWorkflowsApi.endpoints.getStatusWorkflow.initiate('7'),
    )

    // Assert
    expect(result.error).toEqual(failure)
    expect(consoleError).not.toHaveBeenCalled()
  })

  it('keeps the error of a failed load while its retry runs', async () => {
    // Arrange
    const failure = refused({ status: 500 })
    getWorkflow.mockRejectedValueOnce(failure)
    let finish: (value: unknown) => void = () => {}
    getWorkflow.mockImplementationOnce(
      () => new Promise((resolve) => (finish = resolve)),
    )
    const store = createStore()
    const query = store.dispatch(
      statusWorkflowsApi.endpoints.getStatusWorkflow.initiate('7'),
    )
    await query

    // Act
    const retry = query.refetch()
    const during = statusWorkflowsApi.endpoints.getStatusWorkflow.select('7')(
      store.getState(),
    )
    finish(workflow('w-1'))
    await retry

    // Assert
    expect(during.isLoading).toBe(true)
    expect(during.isError).toBe(false)
    expect(during.error).toEqual(failure)
    query.unsubscribe()
  })

  describe('publishStatusWorkflow', () => {
    it.each([
      ['refetches the workflow and the list after a publish', null, 1],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches after a 409', refused({ status: 409 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) publish.mockRejectedValue(failure)
      else publish.mockResolvedValue(undefined)
      const store = createStore()
      const detail = store.dispatch(
        statusWorkflowsApi.endpoints.getStatusWorkflow.initiate('7'),
      )
      const list = store.dispatch(
        statusWorkflowsApi.endpoints.getStatusWorkflows.initiate(undefined),
      )
      await Promise.all([detail, list])
      getWorkflow.mockClear()
      getWorkflows.mockClear()

      // Act
      await store.dispatch(
        statusWorkflowsApi.endpoints.publishStatusWorkflow.initiate('w-1'),
      )
      await flush()

      // Assert
      expect(publish).toHaveBeenCalledTimes(1)
      expect(getWorkflow).toHaveBeenCalledTimes(refetches)
      expect(getWorkflows).toHaveBeenCalledTimes(refetches)
      detail.unsubscribe()
      list.unsubscribe()
    })
  })

  describe('addWorkflowStatus', () => {
    it.each([
      ['refetches the workflow after a status is added', 's-1', 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
    ])('%s', async (_, outcome, refetches) => {
      // Arrange
      if (typeof outcome === 'string') addStatus.mockResolvedValue(outcome)
      else addStatus.mockRejectedValue(outcome)
      const store = createStore()
      const detail = store.dispatch(
        statusWorkflowsApi.endpoints.getStatusWorkflow.initiate('7'),
      )
      await detail
      getWorkflow.mockClear()

      // Act
      await store.dispatch(
        statusWorkflowsApi.endpoints.addWorkflowStatus.initiate({
          workflowId: 'w-1',
          request: { name: 'Ready', category: 'Active', alias: 0 },
        }),
      )
      await flush()

      // Assert
      expect(getWorkflow).toHaveBeenCalledTimes(refetches)
      detail.unsubscribe()
    })
  })
})
