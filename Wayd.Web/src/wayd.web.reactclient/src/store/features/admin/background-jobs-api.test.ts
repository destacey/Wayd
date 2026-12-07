import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import {
  backgroundJobsApi,
  BULK_JOB_CONCURRENCY,
  settleJobsInBatches,
} from './background-jobs-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getStatistics = vi.fn()
const getJobDetail = vi.fn()
const runJob = vi.fn()

// The generated background jobs client, so each endpoint's calls can be counted.
vi.mock(
  import('@/src/services/api/background-jobs'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      backgroundJobsGetStatistics: () => getStatistics(),
      backgroundJobsGetJobDetail: (...args: unknown[]) => getJobDetail(...args),
      backgroundJobsRun: (...args: unknown[]) => runJob(...args),
    } satisfies Partial<
      Record<keyof typeof import('@/src/services/api/background-jobs'), unknown>
    > as unknown as Partial<
      typeof import('@/src/services/api/background-jobs')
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

describe('backgroundJobsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getStatistics.mockResolvedValue({})
  })

  it('returns a failed load as the error, without logging it', async () => {
    // Arrange
    const failure = refused({ status: 404 })
    getJobDetail.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()

    // Act
    const result = await store.dispatch(
      backgroundJobsApi.endpoints.getJobDetail.initiate('42'),
    )

    // Assert
    expect(result.error).toEqual(failure)
    expect(consoleError).not.toHaveBeenCalled()
  })

  describe('runJob', () => {
    it.each([
      ['refetches the statistics once the job is queued', null, 1],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches nothing after a 403', refused({ status: 403 }), 0],
      [
        'refetches after a 500, which may have saved',
        refused({ status: 500 }),
        1,
      ],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) runJob.mockRejectedValue(failure)
      else runJob.mockResolvedValue(undefined)
      const store = createStore()
      const statistics = store.dispatch(
        backgroundJobsApi.endpoints.getJobStatistics.initiate(),
      )
      await statistics
      getStatistics.mockClear()

      // Act
      await store.dispatch(backgroundJobsApi.endpoints.runJob.initiate(5))
      await flush()

      // Assert
      expect(runJob).toHaveBeenCalledWith({ jobTypeId: 5 })
      expect(getStatistics).toHaveBeenCalledTimes(refetches)
      statistics.unsubscribe()
    })
  })
})

describe('settleJobsInBatches', () => {
  it('should act on every job and count the failures', async () => {
    // Arrange
    const jobIds = ['1', '2', '3', '4', '5']
    const acted: string[] = []
    const action = async (jobId: string) => {
      acted.push(jobId)
      if (jobId === '2' || jobId === '4') throw new Error('changed state')
    }

    // Act
    const outcome = await settleJobsInBatches(jobIds, action)

    // Assert — one failure must not stop the jobs after it.
    expect(outcome).toEqual({ total: 5, failed: 2 })
    expect(acted).toEqual(jobIds)
  })

  it('should keep at most the batch size of requests in flight', async () => {
    // Arrange
    const jobIds = Array.from(
      { length: BULK_JOB_CONCURRENCY * 2 + 3 },
      (_, i) => String(i),
    )
    let inFlight = 0
    let peak = 0
    const action = async () => {
      inFlight++
      peak = Math.max(peak, inFlight)
      await Promise.resolve()
      inFlight--
    }

    // Act
    const outcome = await settleJobsInBatches(jobIds, action)

    // Assert
    expect(peak).toBe(BULK_JOB_CONCURRENCY)
    expect(outcome).toEqual({ total: jobIds.length, failed: 0 })
  })
})
