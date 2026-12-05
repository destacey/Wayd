// @vitest-environment jsdom
import { configureStore } from '@reduxjs/toolkit'
import { KpiRecalculation } from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { kpisApi, KpiTarget } from './kpis-api'

const getKpi = vi.fn()
const recalculateKpi = vi.fn()

vi.mock(import('@/src/services/api/kpis'), async (importOriginal) => ({
  ...(await importOriginal()),
  kpisGetKpi: (...args: unknown[]) => getKpi(...args),
  kpisRecalculateKpi: (...args: unknown[]) => recalculateKpi(...args),
}))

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
