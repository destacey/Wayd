import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { systemSettingsApi } from './system-settings-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getGeneral = vi.fn()
const updateGeneral = vi.fn()
const getScheduling = vi.fn()
const updateScheduling = vi.fn()
const getSprintMetrics = vi.fn()
const updateSprintMetrics = vi.fn()
const getKpiMetrics = vi.fn()
const updateKpiMetrics = vi.fn()

// The generated system settings client, so each section's calls can be counted.
vi.mock(
  import('@/src/services/api/system-settings'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      systemSettingsGetGeneralSettings: () => getGeneral(),
      systemSettingsUpdateGeneralSettings: (...args: unknown[]) =>
        updateGeneral(...args),
      systemSettingsGetSchedulingSettings: () => getScheduling(),
      systemSettingsUpdateSchedulingSettings: (...args: unknown[]) =>
        updateScheduling(...args),
      systemSettingsGetSprintMetricsSettings: () => getSprintMetrics(),
      systemSettingsUpdateSprintMetricsSettings: (...args: unknown[]) =>
        updateSprintMetrics(...args),
      systemSettingsGetKpiMetricsSettings: () => getKpiMetrics(),
      systemSettingsUpdateKpiMetricsSettings: (...args: unknown[]) =>
        updateKpiMetrics(...args),
    } satisfies Partial<
      Record<keyof typeof import('@/src/services/api/system-settings'), unknown>
    > as unknown as Partial<
      typeof import('@/src/services/api/system-settings')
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

type Store = ReturnType<typeof createStore>

const { endpoints } = systemSettingsApi

/** Each section's load and save, with a request the save accepts. */
const sections = [
  {
    section: 'general',
    get: getGeneral,
    update: updateGeneral,
    load: (store: Store) =>
      store.dispatch(endpoints.getGeneralSettings.initiate()),
    save: (store: Store) =>
      store.dispatch(
        endpoints.updateGeneralSettings.initiate({ timeZone: 'Europe/London' }),
      ),
  },
  {
    section: 'scheduling',
    get: getScheduling,
    update: updateScheduling,
    load: (store: Store) =>
      store.dispatch(endpoints.getSchedulingSettings.initiate()),
    save: (store: Store) =>
      store.dispatch(
        endpoints.updateSchedulingSettings.initiate({
          defaultCommitmentGraceDays: 1,
          defaultWorkingDays: [],
          workingDayHours: 8,
        }),
      ),
  },
  {
    section: 'sprint metrics',
    get: getSprintMetrics,
    update: updateSprintMetrics,
    load: (store: Store) =>
      store.dispatch(endpoints.getSprintMetricsSettings.initiate()),
    save: (store: Store) =>
      store.dispatch(
        endpoints.updateSprintMetricsSettings.initiate({ sprintWindow: 6 }),
      ),
  },
  {
    section: 'KPI metrics',
    get: getKpiMetrics,
    update: updateKpiMetrics,
    load: (store: Store) =>
      store.dispatch(endpoints.getKpiMetricsSettings.initiate()),
    save: (store: Store) =>
      store.dispatch(
        endpoints.updateKpiMetricsSettings.initiate({ settleDays: 14 }),
      ),
  },
]

describe('systemSettingsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    for (const { get } of sections) get.mockResolvedValue({})
  })

  it.each(sections)(
    'returns a failed $section load as the error, without logging it',
    async ({ get, load }) => {
      // Arrange
      const failure = refused({ status: 500, detail: 'NullReferenceException' })
      get.mockRejectedValue(failure)
      const consoleError = vi.spyOn(console, 'error')
      const store = createStore()

      // Act
      const result = await load(store)

      // Assert
      expect(result.error).toEqual(failure)
      expect(consoleError).not.toHaveBeenCalled()
    },
  )

  describe.each(sections)('saving the $section settings', (section) => {
    it.each([
      ['refetches them after a save', null, 1],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      [
        'refetches after a 500, which may have saved',
        refused({ status: 500 }),
        1,
      ],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      if (failure) section.update.mockRejectedValue(failure)
      else section.update.mockResolvedValue(undefined)
      const store = createStore()
      const settings = section.load(store)
      await settings
      section.get.mockClear()

      // Act
      await section.save(store)
      await flush()

      // Assert
      expect(section.update).toHaveBeenCalledTimes(1)
      expect(section.get).toHaveBeenCalledTimes(refetches)
      settings.unsubscribe()
    })
  })
})
