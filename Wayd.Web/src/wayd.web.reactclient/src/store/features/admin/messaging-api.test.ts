import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { messagingApi } from './messaging-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getCounts = vi.fn()
const getDeadLetter = vi.fn()
const replay = vi.fn()
const discard = vi.fn()

// The generated messaging client, so each endpoint's calls can be counted.
vi.mock(import('@/src/services/api/messaging'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    messagingGetCounts: () => getCounts(),
    messagingGetDeadLetterById: (...args: unknown[]) => getDeadLetter(...args),
    messagingReplayDeadLetters: (...args: unknown[]) => replay(...args),
    messagingDiscardDeadLetters: (...args: unknown[]) => discard(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/messaging'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/messaging')>),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const { endpoints } = messagingApi

describe('messagingApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getCounts.mockResolvedValue({ deadLetter: 2 })
  })

  it('returns a failed load as the error, without logging it', async () => {
    // Arrange
    const failure = refused({ status: 404 })
    getDeadLetter.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()

    // Act
    const result = await store.dispatch(
      endpoints.getDeadLetterById.initiate('m-1'),
    )

    // Assert
    expect(result.error).toEqual(failure)
    expect(consoleError).not.toHaveBeenCalled()
  })

  describe.each([
    { action: 'replay', call: replay, run: endpoints.replayDeadLetters },
    { action: 'discard', call: discard, run: endpoints.discardDeadLetters },
  ])('$action', ({ call, run }) => {
    it.each([
      ['refetches the counts after it lands', null, 1],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches nothing after a 403', refused({ status: 403 }), 0],
      [
        'refetches after a 500, which may have saved',
        refused({ status: 500 }),
        1,
      ],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) call.mockRejectedValue(failure)
      else call.mockResolvedValue(undefined)
      const store = createStore()
      const counts = store.dispatch(endpoints.getMessagingCounts.initiate())
      await counts
      getCounts.mockClear()

      // Act
      await store.dispatch(run.initiate(['m-1']))
      await flush()

      // Assert
      expect(call).toHaveBeenCalledWith({ ids: ['m-1'] })
      expect(getCounts).toHaveBeenCalledTimes(refetches)
      counts.unsubscribe()
    })
  })
})
