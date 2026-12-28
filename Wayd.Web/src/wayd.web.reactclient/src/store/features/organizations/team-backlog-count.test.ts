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

/** A response the test releases when it chooses. */
const held = <T>() => {
  let release: (value: T) => void = () => undefined
  const response = new Promise<T>((resolve) => (release = resolve))
  return { response, release }
}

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

  it('keeps a newer count when an older backlog arrives after it', async () => {
    // Arrange
    const slow = held<unknown[]>()
    getBacklog.mockReturnValueOnce(slow.response).mockResolvedValue(items(5))
    getBacklogCount.mockResolvedValue({ count: 5 })
    const store = createStore()
    const backlog = store.dispatch(getTeamBacklog.initiate('t1'))
    await store.dispatch(getTeamBacklogCount.initiate('t1'))

    // Act
    slow.release(items(3))
    await backlog
    await flush()

    // Assert
    expect(getTeamBacklogCount.select('t1')(store.getState()).data).toBe(5)
    expect(getTeamBacklog.select('t1')(store.getState()).data).toHaveLength(5)
  })

  it('keeps a newer backlog when an older count arrives after it', async () => {
    // Arrange
    const slow = held<{ count: number }>()
    getBacklogCount.mockReturnValue(slow.response)
    getBacklog.mockResolvedValue(items(3))
    const store = createStore()
    void store.dispatch(getTeamBacklogCount.initiate('t1'))
    await store.dispatch(getTeamBacklog.initiate('t1'))

    // Act
    slow.release({ count: 2 })
    await flush()

    // Assert
    expect(getTeamBacklogCount.select('t1')(store.getState()).data).toBe(3)
    expect(getBacklog).toHaveBeenCalledTimes(1)
    expect(getBacklogCount).toHaveBeenCalledTimes(1)
  })

  it('comes from a newer backlog when the count itself fails', async () => {
    // Arrange
    const slow = held<never>()
    getBacklogCount.mockReturnValue(
      slow.response.then(() => Promise.reject(new Error('offline'))),
    )
    getBacklog.mockResolvedValue(items(3))
    const store = createStore()
    const count = store.dispatch(getTeamBacklogCount.initiate('t1'))
    await store.dispatch(getTeamBacklog.initiate('t1'))

    // Act
    slow.release(undefined as never)
    await count
    await flush()

    // Assert
    const cached = getTeamBacklogCount.select('t1')(store.getState())
    expect(cached.data).toBe(3)
    expect(cached.isError).toBe(false)
  })

  it('takes the length of a newer backlog when a later count fails', async () => {
    // Arrange
    const slow = held<unknown[]>()
    const failing = held<undefined>()
    getBacklogCount
      .mockResolvedValueOnce({ count: 1 })
      .mockReturnValue(
        failing.response.then(() => Promise.reject(new Error('offline'))),
      )
    getBacklog.mockReturnValue(slow.response)
    const store = createStore()
    await store.dispatch(getTeamBacklogCount.initiate('t1'))
    const backlog = store.dispatch(getTeamBacklog.initiate('t1'))
    const count = store.dispatch(
      getTeamBacklogCount.initiate('t1', { forceRefetch: true }),
    )

    // Act
    slow.release(items(3))
    await backlog
    failing.release(undefined)
    await count
    await flush()

    // Assert
    expect(getTeamBacklogCount.select('t1')(store.getState()).data).toBe(3)
  })

  it('reads the backlog again on the next count after a reload of it failed', async () => {
    // Arrange
    getBacklog
      .mockResolvedValueOnce(items(1))
      .mockRejectedValueOnce(new Error('offline'))
      .mockResolvedValue(items(5))
    getBacklogCount.mockResolvedValue({ count: 5 })
    const store = createStore()
    await store.dispatch(getTeamBacklog.initiate('t1'))
    await flush()
    const recount = () =>
      store.dispatch(getTeamBacklogCount.initiate('t1', { forceRefetch: true }))
    // The count of 5 is newer, so it reloads the backlog, which fails.
    await recount()
    await flush()
    expect(getBacklog).toHaveBeenCalledTimes(2)

    // Act
    await recount()
    await flush()

    // Assert
    expect(getBacklog).toHaveBeenCalledTimes(3)
    expect(getTeamBacklog.select('t1')(store.getState()).data).toHaveLength(5)
  })

  it('reads the backlog again only once when the system clock goes back', async () => {
    // Arrange
    let now = 2_000_000
    const clock = vi.spyOn(Date, 'now').mockImplementation(() => (now -= 1_000))
    getBacklog.mockResolvedValueOnce(items(1)).mockResolvedValue(items(3))
    getBacklogCount.mockResolvedValue({ count: 5 })
    const store = createStore()
    await store.dispatch(getTeamBacklog.initiate('t1'))
    await flush()

    // Act
    await store.dispatch(
      getTeamBacklogCount.initiate('t1', { forceRefetch: true }),
    )
    await flush()
    clock.mockRestore()

    // Assert
    expect(getBacklog).toHaveBeenCalledTimes(2)
    expect(getTeamBacklogCount.select('t1')(store.getState()).data).toBe(3)
  })
})
