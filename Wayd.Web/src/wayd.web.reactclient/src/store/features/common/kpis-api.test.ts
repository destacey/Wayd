// @vitest-environment jsdom
import { configureStore } from '@reduxjs/toolkit'
import { refused } from '@/src/services/api-response-error-test-utils'
import { KpiRecalculation } from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { kpisApi, KpiTarget } from './kpis-api'

const getKpi = vi.fn()
const recalculateKpi = vi.fn()
const closeKpi = vi.fn()
const getCategories = vi.fn()
const createCategory = vi.fn()

vi.mock(import('@/src/services/api/kpis'), async (importOriginal) => ({
  ...(await importOriginal()),
  kpisGetKpi: (...args: unknown[]) => getKpi(...args),
  kpisRecalculateKpi: (...args: unknown[]) => recalculateKpi(...args),
  kpisClose: (...args: unknown[]) => closeKpi(...args),
}))

vi.mock(
  import('@/src/services/api/kpi-categories'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    kpiCategoriesGetCategories: (...args: unknown[]) => getCategories(...args),
    kpiCategoriesCreate: (...args: unknown[]) => createCategory(...args),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

const target: KpiTarget = {
  subjectType: 'organization.team',
  subjectId: 'team-1',
  kpiId: 'kpi-1',
}

const recalculation = (applied: boolean): KpiRecalculation => ({
  applied,
  requiresConfirmation: !applied,
  skippedCorrected: 0,
  changes: [],
})

const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const failed = (status: number) => refused({ status, detail: 'Refused.' })

describe('kpisApi recalculateKpi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getKpi.mockResolvedValue({})
  })

  it('refreshes nothing while a final value waits for confirmation', async () => {
    // Arrange
    const store = createStore()
    store.dispatch(kpisApi.endpoints.getKpi.initiate(target))
    await flush()
    recalculateKpi.mockResolvedValue(recalculation(false))

    // Act
    await store.dispatch(
      kpisApi.endpoints.recalculateKpi.initiate({ ...target, confirm: false }),
    )
    await flush()

    // Assert
    expect(recalculateKpi).toHaveBeenCalledWith(
      'organization.team',
      'team-1',
      'kpi-1',
      { confirm: false },
    )
    expect(getKpi).toHaveBeenCalledTimes(1)
  })

  it('refreshes the KPI once its values were replaced', async () => {
    // Arrange
    const store = createStore()
    store.dispatch(kpisApi.endpoints.getKpi.initiate(target))
    await flush()
    recalculateKpi.mockResolvedValue(recalculation(true))

    // Act
    await store.dispatch(
      kpisApi.endpoints.recalculateKpi.initiate({ ...target, confirm: true }),
    )
    await flush()

    // Assert
    expect(getKpi).toHaveBeenCalledTimes(2)
  })
})

describe('kpisApi category changes', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getCategories.mockResolvedValue([])
  })

  /** Loads the categories, so the test can count how often a change refetches them. */
  const loadCategories = async (store: ReturnType<typeof createStore>) => {
    await store.dispatch(
      kpisApi.endpoints.getKpiCategories.initiate({ includeInactive: true }),
    )
    getCategories.mockClear()
  }

  it('refetches the categories after one is added', async () => {
    // Arrange
    const store = createStore()
    await loadCategories(store)
    createCategory.mockResolvedValue('cat-2')

    // Act
    await store.dispatch(
      kpisApi.endpoints.createKpiCategory.initiate({ name: 'Flow' }),
    )
    await flush()

    // Assert
    expect(getCategories).toHaveBeenCalledTimes(1)
  })

  it.each([400, 422])(
    'refetches nothing when the server refuses the change with a %i',
    async (status) => {
      // Arrange
      const store = createStore()
      await loadCategories(store)
      createCategory.mockRejectedValue(failed(status))

      // Act
      const result = await store.dispatch(
        kpisApi.endpoints.createKpiCategory.initiate({ name: 'Flow' }),
      )
      await flush()

      // Assert
      expect(result.error).toEqual(failed(status))
      expect(getCategories).not.toHaveBeenCalled()
    },
  )

  it.each([
    [404, 'the category is gone'],
    [409, 'the categories changed under the user'],
    [500, 'a server error says nothing about what was saved'],
  ])('refetches after a %i, since %s', async (status) => {
    // Arrange
    const store = createStore()
    await loadCategories(store)
    createCategory.mockRejectedValue(failed(status))

    // Act
    await store.dispatch(
      kpisApi.endpoints.createKpiCategory.initiate({ name: 'Flow' }),
    )
    await flush()

    // Assert
    expect(getCategories).toHaveBeenCalledTimes(1)
  })
})

describe('kpisApi KPI changes', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getKpi.mockResolvedValue({})
  })

  it('refetches nothing when the server refuses to close a KPI', async () => {
    // Arrange
    const store = createStore()
    await store.dispatch(kpisApi.endpoints.getKpi.initiate(target))
    getKpi.mockClear()
    closeKpi.mockRejectedValue(failed(400))

    // Act
    const result = await store.dispatch(
      kpisApi.endpoints.closeKpi.initiate(target),
    )
    await flush()

    // Assert
    expect(result.error).toEqual(failed(400))
    expect(getKpi).not.toHaveBeenCalled()
  })
})
