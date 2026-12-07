import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { workflowSchemesApi } from './workflow-schemes-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getRecordTypes = vi.fn()
const activate = vi.fn()
const deactivate = vi.fn()
const getScheme = vi.fn()
const getSchemes = vi.fn()
const deleteScheme = vi.fn()

// The generated record types client, so each endpoint's calls can be counted.
vi.mock(import('@/src/services/api/record-types'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    recordTypesGetRecordTypes: (...args: unknown[]) => getRecordTypes(...args),
    recordTypesActivate: (...args: unknown[]) => activate(...args),
    recordTypesDeactivate: (...args: unknown[]) => deactivate(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/record-types'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/record-types')>),
}))

// The generated workflow schemes client, likewise.
vi.mock(
  import('@/src/services/api/workflow-schemes'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      workflowSchemesGetWorkflowScheme: (...args: unknown[]) =>
        getScheme(...args),
      workflowSchemesGetWorkflowSchemes: (...args: unknown[]) =>
        getSchemes(...args),
      workflowSchemesDelete: (...args: unknown[]) => deleteScheme(...args),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/services/api/workflow-schemes'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/services/api/workflow-schemes')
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

describe('workflowSchemesApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getRecordTypes.mockResolvedValue([])
    getScheme.mockResolvedValue({ id: 's-1', key: 3, name: 'Engineering' })
    getSchemes.mockResolvedValue([])
  })

  it.each([
    [true, activate, deactivate],
    [false, deactivate, activate],
  ])(
    'calls the endpoint for isActive %s, and refetches the record types',
    async (isActive, called, notCalled) => {
      // Arrange
      called.mockResolvedValue(undefined)
      const store = createStore()
      const list = store.dispatch(
        workflowSchemesApi.endpoints.getRecordTypes.initiate(undefined),
      )
      await list
      getRecordTypes.mockClear()

      // Act
      const result = await store.dispatch(
        workflowSchemesApi.endpoints.setRecordTypeActive.initiate({
          id: 'rt-1',
          isActive,
        }),
      )
      await flush()

      // Assert
      expect(result.error).toBeUndefined()
      expect(called).toHaveBeenCalledWith('rt-1')
      expect(notCalled).not.toHaveBeenCalled()
      expect(getRecordTypes).toHaveBeenCalledTimes(1)
      list.unsubscribe()
    },
  )

  it('returns a refused activation as the error and refetches nothing', async () => {
    // Arrange
    const failure = refused({ status: 400, detail: 'It is managed.' })
    activate.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()
    const list = store.dispatch(
      workflowSchemesApi.endpoints.getRecordTypes.initiate(undefined),
    )
    await list
    getRecordTypes.mockClear()

    // Act
    const result = await store.dispatch(
      workflowSchemesApi.endpoints.setRecordTypeActive.initiate({
        id: 'rt-1',
        isActive: true,
      }),
    )
    await flush()

    // Assert
    expect(result.error).toEqual(failure)
    expect(getRecordTypes).not.toHaveBeenCalled()
    expect(consoleError).not.toHaveBeenCalled()
    list.unsubscribe()
  })

  it('refetches after an activation fails with a 500, which may have saved', async () => {
    // Arrange
    activate.mockRejectedValue(refused({ status: 500 }))
    const store = createStore()
    const list = store.dispatch(
      workflowSchemesApi.endpoints.getRecordTypes.initiate(undefined),
    )
    await list
    getRecordTypes.mockClear()

    // Act
    await store.dispatch(
      workflowSchemesApi.endpoints.setRecordTypeActive.initiate({
        id: 'rt-1',
        isActive: true,
      }),
    )
    await flush()

    // Assert
    expect(getRecordTypes).toHaveBeenCalledTimes(1)
    list.unsubscribe()
  })

  it('refetches the list but not the deleted scheme after a delete', async () => {
    // Arrange
    deleteScheme.mockResolvedValue(undefined)
    const store = createStore()
    const detail = store.dispatch(
      workflowSchemesApi.endpoints.getWorkflowScheme.initiate('3'),
    )
    const list = store.dispatch(
      workflowSchemesApi.endpoints.getWorkflowSchemes.initiate(undefined),
    )
    await Promise.all([detail, list])
    getScheme.mockClear()
    getSchemes.mockClear()

    // Act
    await store.dispatch(
      workflowSchemesApi.endpoints.deleteWorkflowScheme.initiate('s-1'),
    )
    await flush()

    // Assert
    expect(getSchemes).toHaveBeenCalledTimes(1)
    expect(getScheme).not.toHaveBeenCalled()
    detail.unsubscribe()
    list.unsubscribe()
  })
})
