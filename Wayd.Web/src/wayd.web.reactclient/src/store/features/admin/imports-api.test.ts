import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { importsApi } from './imports-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getById = vi.fn()
const getList = vi.fn()
const cancel = vi.fn()
const apply = vi.fn()

// The generated imports client, so each endpoint's calls can be counted.
vi.mock(import('@/src/services/api/imports'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    importsGetById: (...args: unknown[]) => getById(...args),
    importsGetList: (...args: unknown[]) => getList(...args),
    importsCancel: (...args: unknown[]) => cancel(...args),
    importsApply: (...args: unknown[]) => apply(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/imports'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/imports')>),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const { endpoints } = importsApi

describe('importsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getById.mockResolvedValue({ id: 'i-1' })
    getList.mockResolvedValue({ items: [], totalCount: 0 })
  })

  it('returns a failed load as the error, without logging it', async () => {
    // Arrange
    const failure = refused({ status: 404 })
    getById.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()

    // Act
    const result = await store.dispatch(
      endpoints.getImportProcessById.initiate('i-1'),
    )

    // Assert
    expect(result.error).toEqual(failure)
    expect(consoleError).not.toHaveBeenCalled()
  })

  describe('cancelImportProcess', () => {
    it.each([
      ['refetches the run after it is stopped', null, 1],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches nothing after a 403', refused({ status: 403 }), 0],
      ['refetches after a 409', refused({ status: 409 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) cancel.mockRejectedValue(failure)
      else cancel.mockResolvedValue(undefined)
      const store = createStore()
      const run = store.dispatch(endpoints.getImportProcessById.initiate('i-1'))
      await run
      getById.mockClear()

      // Act
      await store.dispatch(endpoints.cancelImportProcess.initiate('i-1'))
      await flush()

      // Assert
      expect(getById).toHaveBeenCalledTimes(refetches)
      run.unsubscribe()
    })
  })

  describe('applyImportPreflight', () => {
    it.each([
      [
        'refetches the list once the new run exists',
        { id: 'i-2', importType: 'Employees', isPreflight: false },
        1,
      ],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      // A 409 created no run, so there is nothing new to list.
      ['refetches nothing after a 409', refused({ status: 409 }), 0],
    ])('%s', async (_, outcome, refetches) => {
      // Arrange
      if ('kind' in outcome) apply.mockRejectedValue(outcome)
      else apply.mockResolvedValue(outcome)
      const store = createStore()
      const list = store.dispatch(endpoints.getImportProcesses.initiate({}))
      await list
      getList.mockClear()

      // Act
      await store.dispatch(endpoints.applyImportPreflight.initiate('i-1'))
      await flush()

      // Assert
      expect(getList).toHaveBeenCalledTimes(refetches)
      list.unsubscribe()
    })
  })
})
