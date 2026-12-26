import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from './apiSlice'
import { clientFeatureFlagsApi } from './feature-flags-api'
import { teamApi } from './organizations/team-api'
import { WorkDistributionDimension } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'

const getEnabledFlags = vi.fn()

// The generated feature flags client, so the load can fail on cue.
vi.mock(import('@/src/services/api/feature-flags'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    featureFlagsGetEnabledFeatureFlags: () => getEnabledFlags(),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/feature-flags'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/feature-flags')>),
}))

const getTeam = vi.fn()
const getChart = vi.fn()
const getDistribution = vi.fn()
vi.mock(import('@/src/services/api/teams'), async (importOriginal) => ({
  ...(await importOriginal()),
  teamsGetById: ((...args: unknown[]) =>
    getTeam(
      ...args,
    )) as unknown as typeof import('@/src/services/api/teams').teamsGetById,
  teamsGetTeamWorkDistribution: ((...args: unknown[]) =>
    getDistribution(
      ...args,
    )) as unknown as typeof import('@/src/services/api/teams').teamsGetTeamWorkDistribution,
  teamsGetFunctionalOrganizationChart: ((...args: unknown[]) =>
    getChart(
      ...args,
    )) as unknown as typeof import('@/src/services/api/teams').teamsGetFunctionalOrganizationChart,
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

describe('clientFeatureFlagsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('returns the enabled flags', async () => {
    // Arrange
    getEnabledFlags.mockResolvedValue([{ name: 'roadmaps' }])
    const store = createStore()

    // Act
    const result = await store.dispatch(
      clientFeatureFlagsApi.endpoints.getClientFeatureFlags.initiate(),
    )

    // Assert
    expect(result.data).toEqual([{ name: 'roadmaps' }])
  })

  it('returns a failed load as the error, without logging it', async () => {
    // Arrange
    const failure = refused({ status: 500 })
    getEnabledFlags.mockRejectedValue(failure)
    const consoleError = vi.spyOn(console, 'error')
    const store = createStore()

    // Act
    const result = await store.dispatch(
      clientFeatureFlagsApi.endpoints.getClientFeatureFlags.initiate(),
    )

    // Assert
    expect(result.error).toEqual(failure)
    expect(consoleError).not.toHaveBeenCalled()
  })

  const on = [{ name: 'business-organizations', isEnabled: true }]

  it.each([
    ['turned on', [], on, 2],
    ['turned off', on, [], 2],
    ['left as it was', on, [...on, { name: 'kpis', isEnabled: true }], 1],
  ])(
    'reads teams, the chart and reports by owner again only when business organizations change: %s',
    async (_case, before, after, reads) => {
      // Arrange
      getEnabledFlags.mockResolvedValueOnce(before).mockResolvedValue(after)
      getTeam.mockResolvedValue({ id: 'team-1', key: 1 })
      getChart.mockResolvedValue({ organization: [] })
      getDistribution.mockResolvedValue({ groups: [] })
      const store = createStore()
      const flags = store.dispatch(
        clientFeatureFlagsApi.endpoints.getClientFeatureFlags.initiate(),
      )
      await flags
      await store.dispatch(teamApi.endpoints.getTeamDetails.initiate(1))
      await store.dispatch(
        teamApi.endpoints.getFunctionalOrganizationChart.initiate(undefined),
      )
      await store.dispatch(
        teamApi.endpoints.getTeamWorkDistribution.initiate({
          teamType: 'team',
          teamIdOrCode: 'PAY',
          dimension: WorkDistributionDimension.BusinessOrganization,
        } as Parameters<
          typeof teamApi.endpoints.getTeamWorkDistribution.initiate
        >[0]),
      )

      // Act
      await flags.refetch()
      await Promise.all(store.dispatch(apiSlice.util.getRunningQueriesThunk()))

      // Assert
      expect(getTeam).toHaveBeenCalledTimes(reads)
      expect(getChart).toHaveBeenCalledTimes(reads)
      expect(getDistribution).toHaveBeenCalledTimes(reads)
    },
  )
})
