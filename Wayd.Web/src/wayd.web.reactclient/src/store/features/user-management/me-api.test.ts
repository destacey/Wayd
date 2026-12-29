import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { meApi } from './me-api'

const getDoneCount = vi.fn()

vi.mock(import('@/src/services/api/me'), async (importOriginal) => ({
  ...(await importOriginal()),
  meGetDoneWorkItemCount: (...args: unknown[]) => getDoneCount(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets what a finished load dispatched settle before the test looks. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('getMyDoneWorkItemCount', () => {
  beforeEach(() => {
    getDoneCount.mockReset().mockResolvedValue({ count: 4 })
  })

  it('counts from the given instant', async () => {
    // Arrange
    const store = createStore()

    // Act
    const result = await store.dispatch(
      meApi.endpoints.getMyDoneWorkItemCount.initiate(
        '2026-09-01T05:00:00.000Z',
      ),
    )

    // Assert
    expect(result.data).toBe(4)
    const [{ doneFrom }] = getDoneCount.mock.calls[0]
    expect(new Date(doneFrom)).toEqual(new Date('2026-09-01T05:00:00Z'))
  })

  it('is read again when work items change', async () => {
    // Arrange
    const store = createStore()
    await store.dispatch(
      meApi.endpoints.getMyDoneWorkItemCount.initiate(
        '2026-09-01T05:00:00.000Z',
      ),
    )

    // Act
    store.dispatch(meApi.util.invalidateTags([QueryTags.EmployeeWorkItems]))
    await flush()

    // Assert
    expect(getDoneCount).toHaveBeenCalledTimes(2)
  })
})
