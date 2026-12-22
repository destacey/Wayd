import type { Mock } from 'vitest'
import { render, screen } from '@testing-library/react'
import MyTeamsWidget from './my-teams-widget'
import {
  HomeContextResponse,
  Methodology,
  MyTeamSummaryResponse,
  MyTeamsSummaryResponse,
} from '@/src/services/api/wayd.schemas'
import {
  cycleTime,
  setMetric,
} from '@/src/components/common/metrics/metric-set/test-data'
import { homeContext } from '../home-context-test-utils'
import { renderReportingWidget } from '../widget-display-test-utils'

const mockHome: { context?: HomeContextResponse } = {}

vi.mock('../use-home-context', () => ({
  useHomeContext: () => ({ context: mockHome.context, isLoading: false }),
}))

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: () => true }),
}))

vi.mock('next/navigation', () => ({
  useRouter: () => ({ push: vi.fn() }),
}))

vi.mock('@/src/store/features/user-management/me-api', () => ({
  useGetMyTeamsSummaryQuery: vi.fn(),
}))

// The sprint card loads its own sprint, metrics and burn-up; these tests read only which teams get one.
vi.mock('@/src/components/common/planning/active-team-sprint', () => ({
  default: ({
    teamId,
    showBurnUp = true,
  }: {
    teamId: string
    showBurnUp?: boolean
  }) => (
    <div data-testid="active-sprint" data-burn-up={String(showBurnUp)}>
      {teamId}
    </div>
  ),
}))

import { useGetMyTeamsSummaryQuery } from '@/src/store/features/user-management/me-api'

const mockSummary = useGetMyTeamsSummaryQuery as Mock

const team = (
  id: string,
  overrides: Partial<MyTeamSummaryResponse> = {},
): MyTeamSummaryResponse => ({
  team: {
    id,
    key: 7,
    name: `Team ${id}`,
    code: id.toUpperCase(),
    type: 'Team',
  },
  dependencies: { openCount: 0, atRiskCount: 0, unhealthyCount: 0 },
  openRiskCount: 0,
  ...overrides,
})

const loaded = (summary: Partial<MyTeamsSummaryResponse>) => ({
  data: { teams: [], teamsOfTeams: [], dependenciesAtRiskCount: 0, ...summary },
  isLoading: false,
  isError: false,
})

describe('MyTeamsWidget', () => {
  beforeEach(() => {
    mockHome.context = homeContext({ teams: { teamCount: 1 } })
  })

  it('draws the sprint card for a Scrum team with an active sprint', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('a', {
            methodology: Methodology.Scrum,
            sprint: { activeSprint: { id: 's', key: 3, name: 'Sprint 3' } },
          }),
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.getByTestId('active-sprint')).toHaveTextContent('a')
  })

  it('draws the sprint card with its burn-up unless set to figures only', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('a', {
            methodology: Methodology.Scrum,
            sprint: { activeSprint: { id: 's', key: 3, name: 'Sprint 3' } },
          }),
        ],
      }),
    )
    const { rerender } = render(<MyTeamsWidget title="My teams" />)
    expect(screen.getByTestId('active-sprint')).toHaveAttribute(
      'data-burn-up',
      'true',
    )

    // Act
    rerender(
      <MyTeamsWidget title="My teams" settings={{ sprintCard: 'figures' }} />,
    )

    // Assert
    expect(screen.getByTestId('active-sprint')).toHaveAttribute(
      'data-burn-up',
      'false',
    )
  })

  it('says a Scrum team between sprints has none running', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [team('a', { methodology: Methodology.Scrum, sprint: {} })],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.queryByTestId('active-sprint')).not.toBeInTheDocument()
    expect(screen.getByText(/No active sprint/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Team a' })).toHaveAttribute(
      'href',
      '/organizations/teams/7',
    )
  })

  it("shows a Kanban team's home metrics in their order, velocity over cadence periods", () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('a', {
            methodology: Methodology.Kanban,
            metrics: [
              {
                metric: cycleTime(),
                value: { code: 'work.team-cycle-time', value: 3.46 },
              },
              {
                metric: setMetric(),
                value: {
                  code: 'work.team-velocity',
                  value: 21,
                  sizingMethod: 'StoryPoints',
                },
              },
            ],
          }),
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    const titles = screen
      .getAllByText(/^(Cycle Time|Velocity)$/)
      .map((t) => t.textContent)
    expect(titles).toEqual(['Cycle Time', 'Velocity'])
    expect(screen.getByText('Average · Last 90 days')).toBeInTheDocument()
    expect(screen.getByText('Last 6 periods')).toBeInTheDocument()
    expect(screen.getByText('story points')).toBeInTheDocument()
  })

  it('shows a metric without a value with the reason', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('a', {
            methodology: Methodology.Kanban,
            metrics: [
              {
                metric: cycleTime(),
                value: {
                  code: 'work.team-cycle-time',
                  noValueReason: 'No items were finished in the last 90 days.',
                },
              },
            ],
          }),
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.getByText('—')).toBeInTheDocument()
    expect(
      screen.getByText('No items were finished in the last 90 days.'),
    ).toBeInTheDocument()
  })

  it("shows a Scrum team's home metrics under its sprint card, velocity over sprints", () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('a', {
            methodology: Methodology.Scrum,
            sprint: { activeSprint: { id: 's', key: 3, name: 'Sprint 3' } },
            metrics: [
              {
                metric: setMetric(),
                value: { code: 'work.team-velocity', value: 18 },
              },
            ],
          }),
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.getByTestId('active-sprint')).toBeInTheDocument()
    expect(screen.getByText('Velocity')).toBeInTheDocument()
    expect(screen.getByText('Last 6 sprints')).toBeInTheDocument()
  })

  it("shows a Scrum team's home metrics between sprints, under the note that none is running", () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('a', {
            methodology: Methodology.Scrum,
            sprint: { activeSprint: null },
            metrics: [
              {
                metric: setMetric(),
                value: { code: 'work.team-velocity', value: 18 },
              },
            ],
          }),
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.queryByTestId('active-sprint')).not.toBeInTheDocument()
    expect(screen.getByText(/No active sprint/)).toBeInTheDocument()
    expect(screen.getByText('Velocity')).toBeInTheDocument()
    expect(screen.getByText('Last 6 sprints')).toBeInTheDocument()
  })

  it('marks a home metric that no longer applies, with no value or window', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('a', {
            methodology: Methodology.Kanban,
            metrics: [
              {
                metric: setMetric({ name: 'Predictability', applies: false }),
                value: {
                  code: 'work.team-velocity',
                  noValueReason: 'Predictability no longer applies to Team a.',
                },
              },
            ],
          }),
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.getByText('No longer applies')).toBeInTheDocument()
    expect(screen.getByText('—')).toBeInTheDocument()
    expect(screen.queryByText(/^Last /)).not.toBeInTheDocument()
  })

  it('shows no metric cards for a team whose set marks none for the home page', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [team('a', { methodology: Methodology.Kanban, metrics: [] })],
      }),
    )

    // Act
    const { container } = render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(container.querySelector('.ant-statistic')).toBeNull()
    expect(screen.getByRole('link', { name: 'Team a' })).toBeInTheDocument()
  })

  it('links the footer to the team page’s dependencies and risks, with how many are at risk', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('a', {
            dependencies: { openCount: 5, atRiskCount: 1, unhealthyCount: 2 },
            openRiskCount: 1,
          }),
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(
      screen.getByRole('link', { name: /5 dependencies/ }),
    ).toHaveAttribute(
      'href',
      '/organizations/teams/7?section=dependency-management',
    )
    expect(screen.getByText('· 3 at risk')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: '1 open risk' })).toHaveAttribute(
      'href',
      '/organizations/teams/7?section=risk-management',
    )
  })

  it('leaves out a footer item the caller may not see', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [team('a', { dependencies: undefined, openRiskCount: 2 })],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.queryByText(/dependenc/)).not.toBeInTheDocument()
    expect(
      screen.getByRole('link', { name: '2 open risks' }),
    ).toBeInTheDocument()
  })

  it('links View all to the Teams list', () => {
    // Arrange
    mockSummary.mockReturnValue(loaded({ teams: [team('a')] }))

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.getByRole('link', { name: 'View all' })).toHaveAttribute(
      'href',
      '/organizations/teams',
    )
  })

  it('says how it fills for someone on no team, without asking', () => {
    // Arrange
    mockHome.context = homeContext()
    mockSummary.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: false,
    })

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(
      screen.getByText(/You are not a member of a team/),
    ).toBeInTheDocument()
    expect(mockSummary).toHaveBeenCalledWith(undefined, { skip: true })
  })

  it('says when the teams could not be loaded', () => {
    // Arrange
    mockSummary.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: true,
    })

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.getByText('Could not load your teams.')).toBeInTheDocument()
  })

  describe('reported state', () => {
    it('reports loading while the summary loads', () => {
      // Arrange
      mockSummary.mockReturnValue({
        data: undefined,
        isLoading: true,
        isError: false,
      })

      // Act
      const { reportedState } = renderReportingWidget(
        <MyTeamsWidget title="My teams" />,
      )

      // Assert
      expect(reportedState()).toBe('loading')
    })

    it('reports failed, though there is no data, when the query errors', () => {
      // Arrange
      mockSummary.mockReturnValue({
        data: undefined,
        isLoading: false,
        isError: true,
      })

      // Act
      const { reportedState } = renderReportingWidget(
        <MyTeamsWidget title="My teams" />,
      )

      // Assert
      expect(reportedState()).toBe('failed')
    })

    it('reports empty when the home context says the caller is on no team', () => {
      // Arrange
      mockHome.context = homeContext()
      mockSummary.mockReturnValue({
        data: undefined,
        isLoading: false,
        isError: false,
      })

      // Act
      const { reportedState } = renderReportingWidget(
        <MyTeamsWidget title="My teams" />,
      )

      // Assert
      expect(reportedState()).toBe('empty')
    })

    it('reports empty when the summary lists no teams', () => {
      // Arrange
      mockSummary.mockReturnValue(loaded({}))

      // Act
      const { reportedState } = renderReportingWidget(
        <MyTeamsWidget title="My teams" />,
      )

      // Assert
      expect(reportedState()).toBe('empty')
    })

    it('reports rows when the summary lists a team', () => {
      // Arrange
      mockSummary.mockReturnValue(loaded({ teams: [team('a')] }))

      // Act
      const { reportedState } = renderReportingWidget(
        <MyTeamsWidget title="My teams" />,
      )

      // Assert
      expect(reportedState()).toBe('rows')
    })
  })
})

describe('MyTeamsWidget alongside teams of teams', () => {
  beforeEach(() => {
    mockHome.context = homeContext({
      teams: { teamCount: 1, teamOfTeamsCount: 1 },
    })
  })

  it('shows only the teams, saying which team of teams each is part of', () => {
    // Arrange
    mockSummary.mockReturnValue(
      loaded({
        teams: [
          team('pay', {
            partOf: {
              id: 'art',
              key: 3,
              name: 'Release Train',
              code: 'ART',
              type: 'Team of Teams',
            },
          }),
        ],
        teamsOfTeams: [
          {
            team: {
              id: 'art',
              key: 3,
              name: 'Release Train',
              code: 'ART',
              type: 'Team of Teams',
            },
            scrumTeamCount: 0,
            kanbanTeamCount: 0,
            rows: [],
          },
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(screen.getByRole('link', { name: 'Team pay' })).toBeInTheDocument()
    expect(screen.getAllByRole('link', { name: 'Release Train' })).toHaveLength(
      1,
    )
    expect(screen.getByText(/Part of/)).toHaveTextContent(
      'Part of Release Train',
    )
  })

  it('says how it fills for a member of a team of teams only', () => {
    // Arrange
    mockHome.context = homeContext({ teams: { teamOfTeamsCount: 1 } })
    mockSummary.mockReturnValue(
      loaded({
        teamsOfTeams: [
          {
            team: {
              id: 'art',
              key: 3,
              name: 'Release Train',
              code: 'ART',
              type: 'Team of Teams',
            },
            scrumTeamCount: 0,
            kanbanTeamCount: 0,
            rows: [],
          },
        ],
      }),
    )

    // Act
    render(<MyTeamsWidget title="My teams" />)

    // Assert
    expect(
      screen.queryByRole('link', { name: 'Release Train' }),
    ).not.toBeInTheDocument()
    expect(
      screen.getByText(/You are not a member of a team/),
    ).toBeInTheDocument()
  })
})
