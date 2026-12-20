// @vitest-environment jsdom
import { configureStore } from '@reduxjs/toolkit'
import { refused } from '@/src/services/api-response-error-test-utils'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { metricsApi, MetricSubject } from './metrics-api'

const getSet = vi.fn()
const getValues = vi.fn()
const saveSet = vi.fn()
const resetSet = vi.fn()

vi.mock(import('@/src/services/api/metrics'), async (importOriginal) => ({
  ...(await importOriginal()),
  metricsGetMetricSet: (...args: unknown[]) => getSet(...args),
  metricsGetMetricValues: (...args: unknown[]) => getValues(...args),
  metricsSaveMetricSet: (...args: unknown[]) => saveSet(...args),
  metricsResetMetricSet: (...args: unknown[]) => resetSet(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

const subject: MetricSubject = {
  subjectType: 'organization.team',
  subjectId: 'team-1',
}

const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

/** Loads the set and its values, then runs `write`, and counts the reads that follow. */
const readsAfter = async (
  write: (store: ReturnType<typeof createStore>) => Promise<unknown>,
) => {
  const store = createStore()
  const set = store.dispatch(
    metricsApi.endpoints.getMetricSet.initiate(subject),
  )
  const values = store.dispatch(
    metricsApi.endpoints.getMetricValues.initiate(subject),
  )
  await Promise.all([set, values])
  getSet.mockClear()
  getValues.mockClear()

  await write(store)
  await flush()

  set.unsubscribe()
  values.unsubscribe()
  return { set: getSet.mock.calls.length, values: getValues.mock.calls.length }
}

describe('metricsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getSet.mockResolvedValue({})
    getValues.mockResolvedValue([])
  })

  it('reads the set and its values for the subject', async () => {
    // Arrange
    const store = createStore()

    // Act
    await store.dispatch(metricsApi.endpoints.getMetricValues.initiate(subject))

    // Assert
    expect(getValues).toHaveBeenCalledWith('organization.team', 'team-1')
  })

  it.each([
    [
      'a save',
      (store: ReturnType<typeof createStore>) =>
        store.dispatch(
          metricsApi.endpoints.saveMetricSet.initiate({
            ...subject,
            request: { metrics: [] },
          }),
        ),
    ],
    [
      'a reset',
      (store: ReturnType<typeof createStore>) =>
        store.dispatch(metricsApi.endpoints.resetMetricSet.initiate(subject)),
    ],
  ])('reloads the set and its values after %s', async (_case, write) => {
    // Arrange
    saveSet.mockResolvedValue(undefined)
    resetSet.mockResolvedValue(undefined)

    // Act
    const reads = await readsAfter(write)

    // Assert
    expect(reads).toEqual({ set: 1, values: 1 })
  })

  it.each([
    [
      "the team's operating model",
      { type: QueryTags.TeamOperatingModel, id: 'team-1' },
      { set: 1, values: 1 },
    ],
    [
      "the organization's default sets",
      { type: QueryTags.SystemSettings, id: 'team-metric-defaults' },
      { set: 1, values: 1 },
    ],
    [
      'the sprint window',
      { type: QueryTags.SystemSettings, id: 'sprint-metrics' },
      { set: 0, values: 1 },
    ],
    [
      "the team's sprints",
      { type: QueryTags.TeamSprint, id: 'team-1' },
      { set: 0, values: 1 },
    ],
  ] as const)(
    'reloads what %s decides when it changes',
    async (_case, tag, expected) => {
      // Act
      const reads = await readsAfter(async (store) =>
        store.dispatch(apiSlice.util.invalidateTags([tag])),
      )

      // Assert
      expect(reads).toEqual(expected)
    },
  )

  it("leaves another team's set alone when a team's operating model changes", async () => {
    // Act
    const reads = await readsAfter(async (store) =>
      store.dispatch(
        apiSlice.util.invalidateTags([
          { type: QueryTags.TeamOperatingModel, id: 'team-2' },
        ]),
      ),
    )

    // Assert
    expect(reads).toEqual({ set: 0, values: 0 })
  })

  it('reloads nothing when the server refuses the save', async () => {
    // Arrange
    saveSet.mockRejectedValue(refused({ status: 403, detail: 'Refused.' }))

    // Act
    const reads = await readsAfter((store) =>
      store.dispatch(
        metricsApi.endpoints.saveMetricSet.initiate({
          ...subject,
          request: { metrics: [] },
        }),
      ),
    )

    // Assert
    expect(reads).toEqual({ set: 0, values: 0 })
  })
})
