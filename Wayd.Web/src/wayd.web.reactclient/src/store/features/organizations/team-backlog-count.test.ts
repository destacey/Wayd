import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { teamApi } from './team-api'

const getBacklog = vi.fn()
const getBacklogCount = vi.fn()

vi.mock(import('@/src/services/api/teams'), async (importOriginal) => ({
  ...(await importOriginal()),
  teamsGetTeamBacklog: (...args: unknown[]) => getBacklog(...args),
  teamsGetTeamBacklogCount: (...args: unknown[]) => getBacklogCount(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets what a finished load dispatched settle before the test looks. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const items = (count: number) =>
  Array.from({ length: count }, (_, i) => ({ id: `w${i}` }))

const { getTeamBacklog, getTeamBacklogCount } = teamApi.endpoints

describe('team backlog count', () => {
  beforeEach(() => {
    getBacklog.mockReset()
    getBacklogCount.mockReset()
  })

  it('is the number the API counted', async () => {
    // Arrange
    getBacklogCount.mockResolvedValue({ count: 37 })
    const store = createStore()

    // Act
    const result = await store.dispatch(getTeamBacklogCount.initiate('t1'))

    // Assert
    expect(getBacklogCount).toHaveBeenCalledWith('t1')
    expect(result.data).toBe(37)
  })

  it('becomes the length of a backlog loaded after it', async () => {
    // Arrange
    getBacklogCount.mockResolvedValue({ count: 1 })
    getBacklog.mockResolvedValue(items(3))
    const store = createStore()
    await store.dispatch(getTeamBacklogCount.initiate('t1'))

    // Act
    await store.dispatch(getTeamBacklog.initiate('t1'))
    await flush()

    // Assert
    expect(getTeamBacklogCount.select('t1')(store.getState()).data).toBe(3)
    expect(getBacklogCount).toHaveBeenCalledTimes(1)
    expect(getBacklog).toHaveBeenCalledTimes(1)
  })

  it('is left alone when the backlog fails to load', async () => {
    // Arrange
    getBacklogCount.mockResolvedValue({ count: 1 })
    getBacklog.mockRejectedValue(new Error('offline'))
    const store = createStore()
    await store.dispatch(getTeamBacklogCount.initiate('t1'))

    // Act
    await store.dispatch(getTeamBacklog.initiate('t1'))
    await flush()

    // Assert
    expect(getTeamBacklogCount.select('t1')(store.getState()).data).toBe(1)
  })

  it.each([
    ['reads the backlog again when it counts another number', 3, 2],
    ['keeps the backlog when it counts the same number', 1, 1],
  ])('%s', async (_, count, backlogReads) => {
    // Arrange
    getBacklog.mockResolvedValueOnce(items(1)).mockResolvedValue(items(3))
    getBacklogCount.mockResolvedValue({ count })
    const store = createStore()
    await store.dispatch(getTeamBacklog.initiate('t1'))
    await flush()

    // Act
    await store.dispatch(
      getTeamBacklogCount.initiate('t1', { forceRefetch: true }),
    )
    await flush()

    // Assert
    expect(getBacklog).toHaveBeenCalledTimes(backlogReads)
    expect(getTeamBacklogCount.select('t1')(store.getState()).data).toBe(count)
    expect(getTeamBacklog.select('t1')(store.getState()).data).toHaveLength(
      count,
    )
  })
})
