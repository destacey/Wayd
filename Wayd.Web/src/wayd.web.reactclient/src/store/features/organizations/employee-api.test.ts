import { configureStore } from '@reduxjs/toolkit'
import { StatusCategory } from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { apiSlice } from '../apiSlice'
import { employeeApi } from './employee-api'

const getWorkItems = vi.fn()
const getSummary = vi.fn()
const getCycleTime = vi.fn()

vi.mock(import('@/src/services/api/employees'), async (importOriginal) => ({
  ...(await importOriginal()),
  employeesGetEmployeeWorkItems: (...args: unknown[]) => getWorkItems(...args),
  employeesGetEmployeeWorkSummary: (...args: unknown[]) => getSummary(...args),
  employeesGetEmployeeCycleTimeWorkItems: (...args: unknown[]) =>
    getCycleTime(...args),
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

const summary = (openWorkItemsCount: number) => ({
  openWorkItemsCount,
  cycleTime: {
    workItemsCount: 2,
    totalCycleTimeDays: 10,
    averageCycleTimeDays: 5,
  },
})

const {
  getEmployeeOpenWorkItems,
  getEmployeeWorkSummary,
  getEmployeeCycleTimeWorkItems,
} = employeeApi.endpoints

describe('employeeApi work figures', () => {
  beforeEach(() => {
    getWorkItems.mockReset()
    getSummary.mockReset()
    getCycleTime.mockReset()
  })

  it('asks for open work only', async () => {
    // Arrange
    getWorkItems.mockResolvedValue([])
    const store = createStore()

    // Act
    await store.dispatch(getEmployeeOpenWorkItems.initiate('e1'))

    // Assert
    expect(getWorkItems).toHaveBeenCalledWith('e1', {
      statusCategories: [StatusCategory.Proposed, StatusCategory.Active],
    })
  })

  it('brings the summary count in line with a list loaded after it', async () => {
    // Arrange
    getSummary.mockResolvedValue(summary(1))
    getWorkItems.mockResolvedValue(items(3))
    const store = createStore()
    await store.dispatch(getEmployeeWorkSummary.initiate('e1'))

    // Act
    await store.dispatch(getEmployeeOpenWorkItems.initiate('e1'))
    await flush()

    // Assert
    expect(getEmployeeWorkSummary.select('e1')(store.getState()).data).toEqual(
      summary(3),
    )
    expect(getSummary).toHaveBeenCalledTimes(1)
    expect(getWorkItems).toHaveBeenCalledTimes(1)
  })

  it.each([
    ['reads the list again when the summary counts another number', 3, 2],
    ['keeps the list when the summary counts the same number', 1, 1],
  ])('%s', async (_, count, listReads) => {
    // Arrange
    getWorkItems.mockResolvedValueOnce(items(1)).mockResolvedValue(items(3))
    getSummary.mockResolvedValue(summary(count))
    const store = createStore()
    await store.dispatch(getEmployeeOpenWorkItems.initiate('e1'))

    // Act
    await store.dispatch(getEmployeeWorkSummary.initiate('e1'))
    await flush()

    // Assert
    expect(getWorkItems).toHaveBeenCalledTimes(listReads)
    expect(
      getEmployeeOpenWorkItems.select('e1')(store.getState()).data,
    ).toHaveLength(count)
  })

  it('leaves the summary alone when the list fails to load', async () => {
    // Arrange
    getSummary.mockResolvedValue(summary(1))
    getWorkItems.mockRejectedValue(new Error('offline'))
    const store = createStore()
    await store.dispatch(getEmployeeWorkSummary.initiate('e1'))

    // Act
    await store.dispatch(getEmployeeOpenWorkItems.initiate('e1'))
    await flush()

    // Assert
    expect(getEmployeeWorkSummary.select('e1')(store.getState()).data).toEqual(
      summary(1),
    )
  })

  it('keeps a newer summary when an older list arrives after it', async () => {
    // Arrange
    const slow = held<unknown[]>()
    getWorkItems.mockReturnValueOnce(slow.response).mockResolvedValue(items(5))
    getSummary.mockResolvedValue(summary(5))
    const store = createStore()
    const list = store.dispatch(getEmployeeOpenWorkItems.initiate('e1'))
    await store.dispatch(getEmployeeWorkSummary.initiate('e1'))

    // Act
    slow.release(items(3))
    await list
    await flush()

    // Assert
    expect(getEmployeeWorkSummary.select('e1')(store.getState()).data).toEqual(
      summary(5),
    )
    expect(
      getEmployeeOpenWorkItems.select('e1')(store.getState()).data,
    ).toHaveLength(5)
  })

  it('keeps a newer list when an older summary arrives after it', async () => {
    // Arrange
    const slow = held<ReturnType<typeof summary>>()
    getSummary.mockReturnValue(slow.response)
    getWorkItems.mockResolvedValue(items(3))
    const store = createStore()
    void store.dispatch(getEmployeeWorkSummary.initiate('e1'))
    await store.dispatch(getEmployeeOpenWorkItems.initiate('e1'))

    // Act
    slow.release(summary(2))
    await flush()

    // Assert
    expect(getEmployeeWorkSummary.select('e1')(store.getState()).data).toEqual(
      summary(3),
    )
    expect(getWorkItems).toHaveBeenCalledTimes(1)
    expect(getSummary).toHaveBeenCalledTimes(1)
  })

  it.each([
    ['reads the summary again after the report loads its default range', {}, 2],
    [
      'keeps the summary when the report loads another range',
      {
        from: asCalendarDate('2026-09-01'),
        to: asCalendarDate('2026-09-30'),
      },
      1,
    ],
  ])('%s', async (_, range, summaryReads) => {
    // Arrange
    getSummary.mockResolvedValue(summary(1))
    getCycleTime.mockResolvedValue({ workItems: [] })
    const store = createStore()
    await store.dispatch(getEmployeeWorkSummary.initiate('e1'))

    // Act
    await store.dispatch(
      getEmployeeCycleTimeWorkItems.initiate({ employeeId: 'e1', ...range }),
    )
    await flush()

    // Assert
    expect(getSummary).toHaveBeenCalledTimes(summaryReads)
  })

  it('takes the length of a newer list when a refetch of the summary fails', async () => {
    // Arrange
    const failing = held<undefined>()
    getSummary
      .mockResolvedValueOnce(summary(1))
      .mockReturnValue(
        failing.response.then(() => Promise.reject(new Error('offline'))),
      )
    getWorkItems.mockResolvedValue(items(3))
    const store = createStore()
    await store.dispatch(getEmployeeWorkSummary.initiate('e1'))
    const refetch = store.dispatch(
      getEmployeeWorkSummary.initiate('e1', { forceRefetch: true }),
    )
    await store.dispatch(getEmployeeOpenWorkItems.initiate('e1'))

    // Act
    failing.release(undefined)
    await refetch
    await flush()

    // Assert
    expect(getEmployeeWorkSummary.select('e1')(store.getState()).data).toEqual(
      summary(3),
    )
  })
})
