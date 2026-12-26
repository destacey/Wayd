// @vitest-environment jsdom
import { configureStore } from '@reduxjs/toolkit'
import { refused } from '@/src/services/api-response-error-test-utils'
import {
  TeamRelationships,
  ThemeCounting,
  UnestimatedHandling,
  WorkDistributionDimension,
  WorkDistributionMeasure,
} from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { apiSlice } from '../apiSlice'
import { businessOrganizationsApi } from './business-organizations-api'
import { OwnershipSubjectTypes, recordOwnersApi } from './record-owners-api'
import { teamApi } from './team-api'

const {
  getOwner,
  change,
  correct,
  getOwnedTeams,
  getOrganization,
  getTeam,
  getDistribution,
  getActivity,
  addMembership,
  updateMembership,
  removeMembership,
  createTeam,
  updateTeam,
  deactivateTeam,
  end,
  correctEnd,
} = vi.hoisted(() => ({
  getOwner: vi.fn(),
  change: vi.fn(),
  correct: vi.fn(),
  getOwnedTeams: vi.fn(),
  getOrganization: vi.fn(),
  getTeam: vi.fn(),
  getDistribution: vi.fn(),
  getActivity: vi.fn(),
  addMembership: vi.fn(),
  updateMembership: vi.fn(),
  removeMembership: vi.fn(),
  createTeam: vi.fn(),
  updateTeam: vi.fn(),
  deactivateTeam: vi.fn(),
  end: vi.fn(),
  correctEnd: vi.fn(),
}))
vi.mock(import('@/src/services/api/record-owners'), async (importOriginal) => ({
  ...(await importOriginal()),
  recordOwnersGet: getOwner,
  recordOwnersChange: change,
  recordOwnersCorrectPeriod: correct,
}))
vi.mock(
  import('@/src/services/api/business-organizations'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    businessOrganizationsGet: getOrganization,
    businessOrganizationsGetTeams: getOwnedTeams,
    businessOrganizationsEnd: end,
    businessOrganizationsCorrectEnd: correctEnd,
  }),
)
vi.mock(import('@/src/services/api/teams'), async (importOriginal) => ({
  ...(await importOriginal()),
  teamsGetById: getTeam,
  teamsGetTeamWorkDistribution: getDistribution,
  teamsGetActivities: getActivity,
  teamsAddTeamMembership: addMembership,
  teamsUpdateTeamMembership: updateMembership,
  teamsRemoveTeamMembership: removeMembership,
  teamsCreate: createTeam,
  teamsUpdate: updateTeam,
  teamsDeactivate: deactivateTeam,
}))

const subject = {
  subjectType: OwnershipSubjectTypes.Team,
  subjectId: 'team-1',
}

const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

/** A store with everything that shows the owner open, their first loads forgotten. */
const openRecords = async () => {
  const store = configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })
  store.dispatch(recordOwnersApi.endpoints.getRecordOwner.initiate(subject))
  store.dispatch(teamApi.endpoints.getTeamDetails.initiate(14))
  store.dispatch(
    teamApi.endpoints.getTeamActivities.initiate({ idOrKey: 'team-1' }),
  )
  store.dispatch(
    businessOrganizationsApi.endpoints.getBusinessOrganization.initiate('2'),
  )
  store.dispatch(
    businessOrganizationsApi.endpoints.getBusinessOrganizationTeams.initiate(
      'retail',
    ),
  )
  await flush()
  for (const load of everyLoad) load.mockClear()
  return store
}

const everyLoad = [
  getOwner,
  getTeam,
  getOwnedTeams,
  getActivity,
  getOrganization,
]

const expectReloads = (times: number, loads = everyLoad) => {
  for (const load of loads) expect(load).toHaveBeenCalledTimes(times)
}

describe('recordOwnersApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getOwner.mockResolvedValue({ periods: [] })
    getTeam.mockResolvedValue({ id: 'team-1' })
    getOwnedTeams.mockResolvedValue([])
    getActivity.mockResolvedValue({ items: [], totalCount: 0 })
    getOrganization.mockResolvedValue({ id: 'retail' })
    createTeam.mockResolvedValue({ id: 'team-2', key: 15 })
    for (const write of [
      change,
      correct,
      end,
      correctEnd,
      addMembership,
      updateMembership,
      removeMembership,
      updateTeam,
      deactivateTeam,
    ])
      write.mockResolvedValue(undefined)
  })

  it.each([
    ['reloads whatever shows the owner after a change', undefined, 1],
    ['reloads nothing after a refusal', refused({ status: 400 }), 0],
  ])('%s', async (_, failure, times) => {
    // Arrange
    if (failure) change.mockRejectedValue(failure)
    const store = await openRecords()
    const request = {
      organizationId: 'retail',
      effectiveOn: asCalendarDate('2027-01-01'),
    }

    // Act
    await store.dispatch(
      recordOwnersApi.endpoints.changeRecordOwner.initiate({
        ...subject,
        request,
      }),
    )
    await flush()

    // Assert
    expect(change).toHaveBeenCalledWith('organization.team', 'team-1', request)
    expectReloads(times)
  })

  it('reloads whatever shows the owner after a correction', async () => {
    // Arrange
    const store = await openRecords()
    const request = {
      organizationId: 'retail',
      start: asCalendarDate('2027-01-01'),
    }

    // Act
    await store.dispatch(
      recordOwnersApi.endpoints.correctRecordOwnerPeriod.initiate({
        ...subject,
        periodId: 'period-1',
        request,
      }),
    )
    await flush()

    // Assert
    expect(correct).toHaveBeenCalledWith(
      'organization.team',
      'team-1',
      'period-1',
      request,
    )
    expectReloads(1)
  })

  it.each([
    ['ends', businessOrganizationsApi.endpoints.endBusinessOrganization, end],
    [
      'has its end corrected',
      businessOrganizationsApi.endpoints.correctBusinessOrganizationEnd,
      correctEnd,
    ],
  ])(
    'reloads whatever shows an owner after an organization %s',
    async (_, endpoint, call) => {
      // Arrange
      const store = await openRecords()
      const request = {
        lastDay: asCalendarDate('2027-01-01'),
        successorId: 'wholesale',
      }

      // Act
      await store.dispatch(endpoint.initiate({ id: 'retail', request }))
      await flush()

      // Assert
      expect(call).toHaveBeenCalledWith('retail', request)
      expectReloads(1)
    },
  )

  it.each([
    [
      WorkDistributionDimension.BusinessOrganization,
      TeamRelationships.Historical,
      2,
    ],
    [WorkDistributionDimension.Portfolio, TeamRelationships.Current, 2],
    [WorkDistributionDimension.Portfolio, TeamRelationships.Historical, 1],
  ])(
    'after a change, reloads the work distribution report by %s with %s relationships as it needs',
    async (dimension, teamRelationships, loads) => {
      // Arrange
      getDistribution.mockResolvedValue({ groups: [] })
      const store = await openRecords()
      await store.dispatch(
        teamApi.endpoints.getTeamWorkDistribution.initiate({
          teamType: 'team',
          teamIdOrCode: 'PAY',
          from: '2026-07-01',
          to: '2026-09-28',
          dimension,
          measure: WorkDistributionMeasure.Count,
          unestimated: UnestimatedHandling.Exclude,
          themeCounting: ThemeCounting.SplitEvenly,
          teamRelationships,
        }),
      )

      // Act
      await store.dispatch(
        recordOwnersApi.endpoints.changeRecordOwner.initiate({
          ...subject,
          request: {
            organizationId: 'retail',
            effectiveOn: asCalendarDate('2027-01-01'),
          },
        }),
      )
      await flush()

      // Assert
      expect(getDistribution).toHaveBeenCalledTimes(loads)
      expect(getDistribution).toHaveBeenLastCalledWith(
        'PAY',
        expect.objectContaining({
          Dimension: dimension,
          TeamRelationships: teamRelationships,
        }),
      )
    },
  )

  // The open team is not the one changed: it stands for any team beneath it.
  const other = { teamId: 'team-2', parentTeamId: 'team-3' }
  const { endpoints } = teamApi
  it.each([
    [
      'a team joins another',
      endpoints.createTeamMembership.initiate({
        membership: other,
        teamType: 'Team',
      } as Parameters<typeof endpoints.createTeamMembership.initiate>[0]),
      [getOwner, getOwnedTeams, getTeam],
    ],
    [
      'a membership changes',
      endpoints.updateTeamMembership.initiate({
        membership: { ...other, teamMembershipId: 'membership-1' },
        parentTeamId: other.parentTeamId,
        teamType: 'Team',
      } as unknown as Parameters<
        typeof endpoints.updateTeamMembership.initiate
      >[0]),
      [getOwner, getOwnedTeams, getTeam],
    ],
    [
      'a membership is removed',
      endpoints.deleteTeamMembership.initiate({
        ...other,
        teamMembershipId: 'membership-1',
        teamType: 'Team',
      }),
      [getOwner, getOwnedTeams, getTeam],
    ],
    [
      'a team is renamed',
      endpoints.updateTeam.initiate({
        type: 'Team',
        id: 'team-2',
        key: 15,
        name: 'Tribe',
      } as Parameters<typeof endpoints.updateTeam.initiate>[0]),
      [getOwner, getOwnedTeams, getTeam],
    ],
    [
      'a team is created',
      endpoints.createTeam.initiate({
        type: 'Team',
        name: 'Tribe',
      } as Parameters<typeof endpoints.createTeam.initiate>[0]),
      [getOwnedTeams, getOrganization],
    ],
    [
      'a team is deactivated',
      endpoints.deactivateTeam.initiate({
        id: 'team-2',
      } as Parameters<typeof endpoints.deactivateTeam.initiate>[0]),
      [getOwnedTeams],
    ],
  ])('reloads what shows an owner after %s', async (_, write, loads) => {
    // Arrange
    const store = await openRecords()

    // Act
    const result = await store.dispatch(write as never)
    await flush()

    // Assert
    expect(result).not.toHaveProperty('error')
    expectReloads(1, loads)
  })
})
