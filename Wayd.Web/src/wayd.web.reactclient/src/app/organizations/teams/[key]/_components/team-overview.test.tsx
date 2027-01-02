import type { Mock } from 'vitest'
import React from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { passMidnight, startClockAt } from '@/src/hooks/use-today-test-utils'
import TeamOverview from './team-overview'
import { TeamDetailsDto } from '@/src/services/api/wayd.schemas'
import {
  useGetTeamBacklogCountQuery,
  useGetTeamDependenciesQuery,
  useGetTeamRisksQuery,
} from '@/src/store/features/organizations/team-api'
import { useGetTeamMembersQuery } from '@/src/store/features/organization/team-members-api'
import { useGetTeamCapacityQuery } from '@/src/store/features/organization/team-capacity-api'
import {
  useGetMetricSetQuery,
  useGetMetricValuesQuery,
} from '@/src/store/features/common/metrics-api'

vi.mock('@/src/store/features/organizations/team-api', () => ({
  useGetTeamBacklogCountQuery: vi.fn(),
  useGetTeamDependenciesQuery: vi.fn(),
  useGetTeamRisksQuery: vi.fn(),
}))

vi.mock('@/src/store/features/organization/team-members-api', () => ({
  useGetTeamMembersQuery: vi.fn(),
}))

vi.mock('@/src/store/features/organization/team-capacity-api', () => ({
  useGetTeamCapacityQuery: vi.fn(),
}))

vi.mock('@/src/store/features/common/metrics-api', () => ({
  MetricSubjectTypes: { Team: 'organization.team' },
  useGetMetricSetQuery: vi.fn(),
  useGetMetricValuesQuery: vi.fn(),
  useSaveMetricSetMutation: () => [vi.fn(), { isLoading: false }],
  useResetMetricSetMutation: () => [vi.fn(), { isLoading: false }],
}))

const mockBacklogCount = useGetTeamBacklogCountQuery as unknown as Mock
const mockDependencies = useGetTeamDependenciesQuery as unknown as Mock
const mockRisks = useGetTeamRisksQuery as unknown as Mock
const mockMembers = useGetTeamMembersQuery as unknown as Mock
const mockCapacity = useGetTeamCapacityQuery as unknown as Mock
const mockMetricSet = useGetMetricSetQuery as unknown as Mock
const mockMetricValues = useGetMetricValuesQuery as unknown as Mock

// No operating model, so no card reads its periods as cadence periods.
const team = { id: 'team-1', key: 7, name: 'Platform Core' } as TeamDetailsDto

const navigate = vi.fn()
const renderOverview = (capacityEnabled = true, forTeam = team) =>
  render(
    <TeamOverview
      team={forTeam}
      onNavigateToSection={navigate}
      capacityEnabled={capacityEnabled}
    />,
  )

const person = (...percents: number[]) => ({
  allocations: percents.map((percent) => ({ percent })),
})

describe('TeamOverview', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockBacklogCount.mockReturnValue({ data: 0, isLoading: false })
    mockDependencies.mockReturnValue({ data: [], isLoading: false })
    mockRisks.mockReturnValue({ data: [], isLoading: false })
    mockMembers.mockReturnValue({ data: [], isLoading: false })
    mockCapacity.mockReturnValue({ currentData: undefined, isFetching: false })
    mockMetricSet.mockReturnValue({ data: undefined, isLoading: false })
    mockMetricValues.mockReturnValue({ data: undefined, isFetching: false })
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('shows the backlog count without loading the backlog', () => {
    // Arrange
    mockBacklogCount.mockReturnValue({ data: 37, isLoading: false })

    // Act
    renderOverview()

    // Assert
    expect(
      screen.getByRole('button', { name: 'Backlog' }).textContent,
    ).toContain('37')
    expect(mockBacklogCount).toHaveBeenCalledWith(team.id, { skip: false })
  })

  it('draws the backlog tile without a figure while the count loads', () => {
    // Arrange
    mockBacklogCount.mockReturnValue({ data: undefined, isLoading: true })

    // Act
    renderOverview()

    // Assert
    const tile = screen.getByRole('button', { name: 'Backlog' })
    expect(tile.querySelector('.ant-skeleton')).toBeInTheDocument()
  })

  it('offers a retry when the backlog count fails to load', async () => {
    // Arrange
    const refetch = vi.fn()
    mockBacklogCount.mockReturnValue({
      data: undefined,
      isLoading: false,
      isFetching: false,
      error: { kind: 'api-response', status: 500, url: '', headers: {} },
      refetch,
    })

    // Act
    renderOverview()
    await userEvent.click(screen.getByRole('button', { name: /Retry/ }))

    // Assert
    expect(
      screen.getByText('Failed to load the backlog count.'),
    ).toBeInTheDocument()
    expect(refetch).toHaveBeenCalledTimes(1)
  })

  it('keeps the error up, without a loading tile, while a retry runs', () => {
    // Arrange
    mockBacklogCount.mockReturnValue({
      data: undefined,
      isLoading: true,
      isFetching: true,
      error: { kind: 'api-response', status: 500, url: '', headers: {} },
    })

    // Act
    renderOverview()

    // Assert
    expect(
      screen.getByText('Failed to load the backlog count.'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Backlog')).toBeNull()
  })

  it('shows neither tile nor error to someone who may not see work items', () => {
    // Arrange
    mockBacklogCount.mockReturnValue({
      data: undefined,
      isLoading: false,
      error: { kind: 'api-response', status: 403, url: '', headers: {} },
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.queryByText('Backlog')).toBeNull()
    expect(screen.queryByText('Failed to load the backlog count.')).toBeNull()
  })

  it('leaves the backlog tile out when the backlog is empty', () => {
    // Arrange / Act
    renderOverview()

    // Assert
    expect(screen.queryByText('Backlog')).toBeNull()
  })

  it("shows today's allocations as full-time equivalents", () => {
    // Arrange
    mockCapacity.mockReturnValue({
      currentData: { people: [person(100), person(50, 30), person(40)] },
      isFetching: false,
    })

    // Act
    renderOverview()

    // Assert
    const tile = screen.getByRole('button', { name: 'Capacity' })
    expect(tile).toHaveTextContent('2.2')
    expect(tile).toHaveTextContent('FTE')
  })

  it("asks for capacity on today's date in the team's time zone", () => {
    // Arrange
    // Noon UTC on 10 March is already 11 March in Auckland (UTC+13).
    vi.useFakeTimers().setSystemTime(new Date('2026-03-10T12:00:00Z'))
    const aucklandTeam = {
      ...team,
      operatingModel: { timeZone: 'Pacific/Auckland' },
    } as TeamDetailsDto

    // Act
    renderOverview(true, aucklandTeam)

    // Assert
    const [args, options] = mockCapacity.mock.calls[0]
    expect(args).toEqual({
      teamId: team.id,
      teamType: 'Team',
      from: '2026-03-11',
      to: '2026-03-11',
    })
    expect(options.skip).toBe(false)
  })

  it("asks for the new day's capacity once midnight passes in the team's time zone", () => {
    // Arrange
    // 10:59:30 UTC is half a minute before midnight in Auckland (UTC+13).
    startClockAt(new Date('2026-03-10T10:59:30Z'))
    renderOverview(true, {
      ...team,
      operatingModel: { timeZone: 'Pacific/Auckland' },
    } as TeamDetailsDto)
    const before = mockCapacity.mock.calls.at(-1)![0]

    // Act
    passMidnight()

    // Assert
    expect(before).toMatchObject({ from: '2026-03-10', to: '2026-03-10' })
    expect(mockCapacity.mock.calls.at(-1)![0]).toMatchObject({
      from: '2026-03-11',
      to: '2026-03-11',
    })
  })

  it("offers a retry when the new day's capacity fails to load", async () => {
    // Arrange
    // 10:59:30 UTC is half a minute before midnight in Auckland (UTC+13).
    startClockAt(new Date('2026-03-10T10:59:30Z'))
    const refetch = vi.fn()
    mockCapacity.mockImplementation(({ from }: { from: string }) =>
      from === '2026-03-10'
        ? { currentData: { people: [person(100)] }, isFetching: false }
        : {
            currentData: undefined,
            isFetching: false,
            error: { kind: 'network', message: 'Failed to fetch' },
            refetch,
          },
    )
    renderOverview(true, {
      ...team,
      operatingModel: { timeZone: 'Pacific/Auckland' },
    } as TeamDetailsDto)
    const before = screen.queryByRole('button', { name: 'Capacity' })

    // Act
    passMidnight()
    await userEvent.click(screen.getByRole('button', { name: /Retry/ }))

    // Assert
    expect(before).not.toBeNull()
    expect(screen.getByText('Failed to load the capacity.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Capacity' })).toBeNull()
    expect(refetch).toHaveBeenCalledTimes(1)
  })

  it('keeps the capacity error up, without a loading tile, while a retry runs', () => {
    // Arrange
    mockCapacity.mockReturnValue({
      currentData: undefined,
      isFetching: true,
      error: { kind: 'network', message: 'Failed to fetch' },
      refetch: vi.fn(),
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.getByText('Failed to load the capacity.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Capacity' })).toBeNull()
  })

  it('keeps the tile, with no error, when a later refetch fails', () => {
    // Arrange
    mockCapacity.mockReturnValue({
      currentData: { people: [person(100)] },
      isFetching: false,
      error: { kind: 'network', message: 'Failed to fetch' },
      refetch: vi.fn(),
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.getByRole('button', { name: 'Capacity' })).toHaveTextContent(
      'FTE',
    )
    expect(screen.queryByText('Failed to load the capacity.')).toBeNull()
  })

  it('shows a skeleton while the capacity loads', () => {
    // Arrange
    mockCapacity.mockReturnValue({ currentData: undefined, isFetching: true })

    // Act
    renderOverview()

    // Assert
    const tile = screen.getByRole('button', { name: 'Capacity' })
    expect(tile).not.toHaveTextContent('FTE')
  })

  it('opens the capacity section when the tile is clicked', async () => {
    // Arrange
    mockCapacity.mockReturnValue({
      currentData: { people: [person(100)] },
      isFetching: false,
    })
    renderOverview()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Capacity' }))

    // Assert
    expect(navigate).toHaveBeenCalledWith('capacity')
  })

  it.each([
    ['nobody is allocated today', []],
    ['the allocations round to 0.0 FTE', [person(4)]],
  ])('omits the tile when %s', (_case, people) => {
    // Arrange
    mockCapacity.mockReturnValue({
      currentData: { people },
      isFetching: false,
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.getByRole('button', { name: 'Members' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Capacity' })).toBeNull()
  })

  it('shows the tile once the allocations reach 0.1 FTE', () => {
    // Arrange
    mockCapacity.mockReturnValue({
      currentData: { people: [person(5)] },
      isFetching: false,
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.getByRole('button', { name: 'Capacity' })).toHaveTextContent(
      '0.1',
    )
  })

  it('omits the tile and skips the query when capacity management is off', () => {
    // Arrange
    mockCapacity.mockReturnValue({
      currentData: { people: [person(100)] },
      isFetching: false,
    })

    // Act
    renderOverview(false)

    // Assert
    expect(screen.queryByRole('button', { name: 'Capacity' })).toBeNull()
    expect(mockCapacity.mock.calls[0][1].skip).toBe(true)
  })

  describe('metrics', () => {
    const metric = (code: string, name: string) => ({
      code,
      name,
      description: `${name}.`,
      kind: 'Count' as const,
      unit: { label: null, countsInSizing: true, followsSizing: true },
      showOnHome: true,
      applies: true,
      window: { length: 5, unit: 'Periods' as const },
      windowIsDefault: true,
      samplingIsDefault: true,
    })

    const showsVelocity = () => {
      mockMetricSet.mockReturnValue({
        data: {
          subjectType: 'organization.team',
          subjectId: 'team-1',
          name: 'Platform Core',
          canManage: false,
          isDefault: true,
          metrics: [metric('work.team-velocity', 'Velocity')],
          available: [],
        },
        isLoading: false,
      })
      mockMetricValues.mockReturnValue({
        data: [
          {
            code: 'work.team-velocity',
            value: 21,
            sizingMethod: 'StoryPoints',
            sampleSize: 5,
          },
        ],
        isFetching: false,
      })
    }

    it("opens the sprint metrics report at a Scrum team's velocity window", async () => {
      // Arrange
      showsVelocity()
      render(
        <TeamOverview
          team={team}
          hasEverBeenScrum
          onNavigateToSection={navigate}
        />,
      )

      // Act
      await userEvent.click(screen.getByRole('button', { name: /^Velocity:/ }))

      // Assert
      expect(screen.getByText('Last 5 sprints')).toBeInTheDocument()
      expect(navigate).toHaveBeenCalledWith('sprint-metrics', { window: '5' })
    })

    it("reads a Kanban team's velocity over its cadence periods, and opens the velocity report at that window", async () => {
      // Arrange
      showsVelocity()
      const kanban = {
        ...team,
        operatingModel: { methodology: 'Kanban', cadenceWeeks: 2 },
      } as TeamDetailsDto
      render(<TeamOverview team={kanban} onNavigateToSection={navigate} />)

      // Act
      await userEvent.click(screen.getByRole('button', { name: /^Velocity:/ }))

      // Assert
      expect(screen.getByText('Last 5 periods')).toBeInTheDocument()
      expect(navigate).toHaveBeenCalledWith('velocity', { window: '5' })
    })

    it('opens the cycle time report at the card’s own window and sampling', async () => {
      // Arrange
      vi.useFakeTimers({ toFake: ['Date'] })
      vi.setSystemTime(new Date('2026-12-20T12:00:00Z'))
      mockMetricSet.mockReturnValue({
        data: {
          subjectType: 'organization.team',
          subjectId: 'team-1',
          name: 'Platform Core',
          canManage: false,
          isDefault: false,
          metrics: [
            {
              ...metric('work.team-cycle-time', 'Cycle Time'),
              kind: 'Duration' as const,
              window: { length: 30, unit: 'Days' as const },
              sampling: {
                statistic: 'Median' as const,
                percentile: 85,
                outlierMethod: 'Forecasting' as const,
              },
            },
          ],
          available: [],
        },
        isLoading: false,
      })
      mockMetricValues.mockReturnValue({
        data: [{ code: 'work.team-cycle-time', value: 4, sampleSize: 9 }],
        isFetching: false,
      })
      const utc = {
        ...team,
        operatingModel: { methodology: 'Kanban', timeZone: 'UTC' },
      } as TeamDetailsDto
      render(<TeamOverview team={utc} onNavigateToSection={navigate} />)

      try {
        // Act
        await userEvent.click(
          screen.getByRole('button', { name: /^Cycle Time:/ }),
        )

        // Assert — the 30 days ending today, as the card counts them
        expect(navigate).toHaveBeenCalledWith('cycle-time-report', {
          from: '2026-11-21',
          to: '2026-12-20',
          statistic: 'Median',
          percentile: '85',
          outliers: 'Forecasting',
        })
      } finally {
        vi.useRealTimers()
      }
    })
  })
})
