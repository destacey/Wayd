import { fireEvent, render, screen } from '@testing-library/react'
import dayjs from 'dayjs'
import {
  TeamRelationships,
  WorkDistributionDimension,
  WorkDistributionGroupKind,
  WorkDistributionMeasure,
  TeamWorkDistributionDto,
  ThemeCounting,
  UnestimatedHandling,
} from '@/src/services/api/wayd.schemas'
import { useGetTeamWorkDistributionQuery } from '@/src/store/features/organizations/team-api'
import {
  WorkDistributionReport,
  WorkDistributionReportView,
  WorkDistributionSettings,
} from './work-distribution-report'
import { asCalendarDate } from '@/src/utils/calendar-date'

vi.mock('@/src/store/features/organizations/team-api', () => ({
  useGetTeamWorkDistributionQuery: vi.fn(),
}))

const mockUseFeatureFlag = vi.fn()
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: (name: string) => mockUseFeatureFlag(name),
}))

const mockHasPermissionClaim = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
}))

beforeEach(() => {
  mockUseFeatureFlag.mockReturnValue({ isEnabled: true, isLoading: false })
  mockHasPermissionClaim.mockReturnValue(true)
})

const settings: WorkDistributionSettings = {
  range: [
    dayjs(asCalendarDate('2026-07-01')),
    dayjs(asCalendarDate('2026-09-28')),
  ],
  dimension: WorkDistributionDimension.Portfolio,
  measure: WorkDistributionMeasure.Count,
  unestimated: UnestimatedHandling.Exclude,
  themeCounting: ThemeCounting.SplitEvenly,
  teamRelationships: TeamRelationships.Historical,
}

const createWorkDistribution = (
  dimension: WorkDistributionDimension = WorkDistributionDimension.Portfolio,
): TeamWorkDistributionDto =>
  ({
    dimension,
    teamRelationships: TeamRelationships.Historical,
    team: {
      id: 't1',
      key: 1,
      name: 'Platform ART',
      code: 'ART',
      type: 'Team of Teams',
    },
    from: new Date('2026-07-01'),
    to: new Date('2026-09-28'),
    timeZone: 'Europe/London',
    summary: {
      itemsCompleted: 4,
      itemsInPointSizedTeams: 3,
      estimatedItems: 2,
      storyPoints: 8,
      filledItems: 0,
      filledStoryPoints: 0,
      teamsIncluded: 2,
      excludedTeams: [],
      noProjectItems: 1,
      noProjectShare: 25,
    },
    groups: [
      {
        id: 'portfolio:1',
        kind: WorkDistributionGroupKind.Record,
        recordId: 'p1',
        recordKey: '1',
        name: 'Customer Experience',
        projectKeys: ['ATLAS'],
        programCount: 0,
        items: 3,
        storyPoints: 8,
        filledStoryPoints: 0,
        value: 3,
        share: 75,
        largestContributor: {
          teamId: 'a',
          code: 'PAY',
          name: 'Payments Team',
          value: 2,
          items: 2,
        },
      },
      {
        id: 'no-project',
        kind: WorkDistributionGroupKind.NoProject,
        name: 'No project',
        projectKeys: [],
        programCount: 0,
        items: 1,
        storyPoints: 0,
        filledStoryPoints: 0,
        value: 1,
        share: 25,
      },
    ],
    teams: [],
    periods: [],
    ownerChanges: [],
  }) as unknown as TeamWorkDistributionDto

describe('WorkDistributionReport', () => {
  it.each([
    [
      'Pacific/Kiritimati',
      asCalendarDate('2026-06-25'),
      asCalendarDate('2026-09-22'),
    ],
    ['Etc/GMT+12', asCalendarDate('2026-06-23'), asCalendarDate('2026-09-20')],
  ])(
    'ends the default range on yesterday in the team time zone %s',
    (timeZone, from, to) => {
      // Arrange
      vi.useFakeTimers({ now: new Date('2026-09-22T11:00:00Z') })
      const query = vi.mocked(useGetTeamWorkDistributionQuery)
      query.mockReturnValue({
        data: undefined,
        isFetching: true,
        error: undefined,
      } as unknown as ReturnType<typeof useGetTeamWorkDistributionQuery>)

      try {
        // Act
        render(
          <WorkDistributionReport
            teamType="team"
            teamCode="PAY"
            timeZone={timeZone}
          />,
        )

        // Assert
        expect(query).toHaveBeenLastCalledWith(
          expect.objectContaining({ from, to }),
        )
      } finally {
        vi.useRealTimers()
      }
    },
  )
})

describe('WorkDistributionReportView', () => {
  it('names the time zone the days are counted in', () => {
    // Act
    render(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={settings}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )

    // Assert
    expect(
      screen.getByText(
        /whole days in the team of teams' time zone, Europe\/London at the end of the range/,
      ),
    ).toBeInTheDocument()
  })

  it('lists each group with its share and names no project work', () => {
    render(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={settings}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )

    expect(
      screen.getByRole('link', { name: 'Customer Experience' }),
    ).toHaveAttribute('href', '/ppm/portfolios/1')
    expect(screen.getAllByText('No project').length).toBeGreaterThan(0)
    expect(screen.getByText('Payments Team · 2 of 3 items')).toBeInTheDocument()
  })

  it('offers the By Team view only for a team of teams', () => {
    const { rerender } = render(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={settings}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )
    expect(screen.getByRole('tab', { name: 'By Team' })).toBeInTheDocument()

    rerender(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={settings}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams={false}
      />,
    )
    expect(
      screen.queryByRole('tab', { name: 'By Team' }),
    ).not.toBeInTheDocument()
  })

  it('offers share of team effort only for a team of teams', () => {
    const { rerender } = render(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={settings}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )
    expect(screen.getByText('Share of Team Effort')).toBeInTheDocument()

    rerender(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={settings}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams={false}
      />,
    )
    expect(screen.queryByText('Share of Team Effort')).not.toBeInTheDocument()
  })

  it('names the teams that do not size in points under story points', () => {
    // Arrange
    const distribution = createWorkDistribution()
    distribution.summary.excludedTeams = [
      { id: 'j', code: 'NOVA', name: 'Team Nova' },
    ]

    // Act
    render(
      <WorkDistributionReportView
        distribution={distribution}
        isLoading={false}
        settings={{ ...settings, measure: WorkDistributionMeasure.StoryPoints }}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )

    // Assert
    expect(
      screen.getByText("Team Nova doesn't size in points"),
    ).toBeInTheDocument()
  })

  it('asks about unestimated items under share of team effort too', () => {
    // Act
    render(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={{ ...settings, measure: WorkDistributionMeasure.TeamEffort }}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )

    // Assert
    expect(screen.getByText('Unestimated items')).toBeInTheDocument()
  })

  it('asks about unestimated items only when measuring estimates', () => {
    const { rerender } = render(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={settings}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )
    expect(screen.queryByText('Unestimated items')).not.toBeInTheDocument()

    rerender(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={{ ...settings, measure: WorkDistributionMeasure.StoryPoints }}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )
    expect(screen.getByText('Unestimated items')).toBeInTheDocument()
    expect(screen.getByText('Estimated')).toBeInTheDocument()
  })

  it('warns that shares overlap when themes count fully', () => {
    render(
      <WorkDistributionReportView
        distribution={createWorkDistribution(
          WorkDistributionDimension.StrategicTheme,
        )}
        isLoading={false}
        settings={{
          ...settings,
          dimension: WorkDistributionDimension.StrategicTheme,
          themeCounting: ThemeCounting.CountFully,
        }}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )

    expect(screen.getByText(/add up to more than 100%/)).toBeInTheDocument()
  })

  it('reports a new dimension through onSettingsChange', () => {
    const onSettingsChange = vi.fn()
    render(
      <WorkDistributionReportView
        distribution={createWorkDistribution()}
        isLoading={false}
        settings={settings}
        onSettingsChange={onSettingsChange}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )

    fireEvent.click(screen.getByText('Work type'))

    expect(onSettingsChange).toHaveBeenCalledWith({
      ...settings,
      dimension: WorkDistributionDimension.WorkType,
    })
  })

  it('shows an empty state when nothing was completed', () => {
    const distribution = createWorkDistribution()
    distribution.summary.itemsCompleted = 0
    render(
      <WorkDistributionReportView
        distribution={distribution}
        isLoading={false}
        settings={settings}
        onSettingsChange={vi.fn()}
        offersBusinessOrganizations
        isTeamOfTeams
      />,
    )

    expect(
      screen.getByText('No completed work in this date range'),
    ).toBeInTheDocument()
  })

  describe('team relationships', () => {
    const renderReport = (
      distribution: TeamWorkDistributionDto,
      isTeamOfTeams = true,
    ) =>
      render(
        <WorkDistributionReportView
          distribution={distribution}
          isLoading={false}
          settings={settings}
          onSettingsChange={vi.fn()}
          offersBusinessOrganizations={false}
          isTeamOfTeams={isTeamOfTeams}
        />,
      )

    it.each([
      [true, 1],
      [false, 0],
    ])(
      'are offered by portfolio when team of teams is %s',
      (isTeamOfTeams, shown) => {
        // Act
        renderReport(createWorkDistribution(), isTeamOfTeams)

        // Assert
        expect(screen.queryAllByText('Team relationships')).toHaveLength(shown)
      },
    )

    it('name the teams whose work is left out, even when nothing else is counted', () => {
      // Arrange
      const distribution = createWorkDistribution()
      distribution.summary.itemsCompleted = 0
      distribution.leftOut = {
        items: 120,
        teams: [
          { id: 'm', code: 'MOB', name: 'Mobile Team' },
          { id: 'a', code: 'PAY', name: 'Payments Team' },
        ],
      }

      // Act
      renderReport(distribution)

      // Assert
      const alert = screen.getByRole('alert')
      expect(alert).toHaveTextContent('120 completed items not included.')
      expect(alert).toHaveTextContent(
        'Done by Mobile Team, Payments Team while part of this team of teams, which they have since left.',
      )
    })
  })

  describe('by business organization', () => {
    const byOwner = {
      ...settings,
      dimension: WorkDistributionDimension.BusinessOrganization,
    }

    const createOwnerDistribution = () => {
      const distribution = createWorkDistribution(
        WorkDistributionDimension.BusinessOrganization,
      )
      distribution.groups = [
        {
          ...distribution.groups[0],
          id: 'organization:2',
          recordKey: '2',
          recordCode: 'RET',
          name: 'Retail',
        },
      ]
      return distribution
    }

    const renderReport = (
      distribution = createOwnerDistribution(),
      onSettingsChange = vi.fn(),
    ) => {
      render(
        <WorkDistributionReportView
          distribution={distribution}
          isLoading={false}
          settings={{
            ...byOwner,
            teamRelationships: distribution.teamRelationships,
          }}
          onSettingsChange={onSettingsChange}
          offersBusinessOrganizations
          isTeamOfTeams
        />,
      )
      return onSettingsChange
    }

    it('is offered only while business organizations are on', () => {
      // Arrange
      vi.mocked(useGetTeamWorkDistributionQuery).mockReturnValue({
        data: createWorkDistribution(),
        isFetching: false,
      } as unknown as ReturnType<typeof useGetTeamWorkDistributionQuery>)
      const report = <WorkDistributionReport teamType="team" teamCode="PAY" />

      // Act
      const { unmount } = render(report)

      // Assert
      expect(mockUseFeatureFlag).toHaveBeenCalledWith('business-organizations')
      expect(screen.getByText('Business organization')).toBeInTheDocument()

      // Act
      unmount()
      mockUseFeatureFlag.mockReturnValue({ isEnabled: false, isLoading: false })
      render(report)

      // Assert
      expect(
        screen.queryByText('Business organization'),
      ).not.toBeInTheDocument()
    })

    it('reports the chosen relationships through onSettingsChange', () => {
      // Arrange
      const onSettingsChange = renderReport()

      // Act
      fireEvent.click(screen.getByText('Current'))

      // Assert
      expect(onSettingsChange).toHaveBeenCalledWith({
        ...byOwner,
        teamRelationships: TeamRelationships.Current,
      })
    })

    it.each([
      [TeamRelationships.Current, /under its team's current owner/],
      [TeamRelationships.Historical, /on the day it was done\./],
    ])(
      'names a change of owner in the range by %s relationships',
      (relationships, note) => {
        // Arrange
        const distribution = createOwnerDistribution()
        distribution.ownerChanges = [
          {
            date: asCalendarDate('2026-08-15'),
            from: { id: 'o1', key: 1, code: 'WHO', name: 'Wholesale' },
            to: { id: 'o2', key: 2, code: 'RET', name: 'Retail' },
            teams: [
              { id: 'm', code: 'MOB', name: 'Mobile Team' },
              { id: 'a', code: 'PAY', name: 'Payments Team' },
            ],
          },
        ]

        // Act
        distribution.teamRelationships = relationships
        renderReport(distribution)

        // Assert
        const alert = screen.getByRole('alert')
        expect(alert).toHaveTextContent(
          'Mobile Team, Payments Team went from WHO · Wholesale to RET · Retail',
        )
        expect(alert).toHaveTextContent(note)
      },
    )

    it('describes the results by what they hold while the next ones load', () => {
      // Arrange — historical by organization, with current by portfolio asked for
      const distribution = createOwnerDistribution()
      distribution.teamRelationships = TeamRelationships.Historical
      distribution.ownerChanges = [
        {
          date: asCalendarDate('2026-08-15'),
          from: { id: 'o1', key: 1, code: 'WHO', name: 'Wholesale' },
          to: { id: 'o2', key: 2, code: 'RET', name: 'Retail' },
          teams: [{ id: 'm', code: 'MOB', name: 'Mobile Team' }],
        },
      ]

      // Act
      render(
        <WorkDistributionReportView
          distribution={distribution}
          isLoading
          settings={{
            ...settings,
            teamRelationships: TeamRelationships.Current,
          }}
          onSettingsChange={vi.fn()}
          offersBusinessOrganizations
          isTeamOfTeams
        />,
      )

      // Assert
      expect(screen.getByRole('alert')).toHaveTextContent(
        /on the day it was done/,
      )
      expect(
        screen.getByRole('link', { name: 'RET · Retail' }),
      ).toHaveAttribute('href', '/organizations/business-organizations/2')
    })

    it('goes back to portfolios when the feature is turned off while chosen', () => {
      // Arrange
      const query = vi.mocked(useGetTeamWorkDistributionQuery)
      query.mockReturnValue({
        data: createWorkDistribution(),
        isFetching: false,
      } as unknown as ReturnType<typeof useGetTeamWorkDistributionQuery>)
      const { rerender } = render(
        <WorkDistributionReport teamType="team" teamCode="PAY" />,
      )
      fireEvent.click(screen.getByText('Business organization'))
      fireEvent.click(screen.getByText('Current'))
      expect(query).toHaveBeenLastCalledWith(
        expect.objectContaining({
          dimension: WorkDistributionDimension.BusinessOrganization,
          teamRelationships: TeamRelationships.Current,
        }),
      )

      // Act
      mockUseFeatureFlag.mockReturnValue({ isEnabled: false, isLoading: false })
      rerender(
        <WorkDistributionReport
          teamType="team"
          teamCode="PAY"
          timeZone="UTC"
        />,
      )

      // Assert
      expect(query).toHaveBeenLastCalledWith(
        expect.objectContaining({
          dimension: WorkDistributionDimension.Portfolio,
        }),
      )
    })

    it('says nothing about ownership when it did not change', () => {
      // Act
      renderReport()

      // Assert
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('links an organization only for a viewer who can open it', () => {
      // Arrange
      mockHasPermissionClaim.mockImplementation(
        (claim: string) => claim !== 'Permissions.BusinessOrganizations.View',
      )

      // Act
      renderReport()

      // Assert
      expect(screen.getAllByText('RET · Retail').length).toBeGreaterThan(0)
      expect(
        screen.queryByRole('link', { name: 'RET · Retail' }),
      ).not.toBeInTheDocument()
    })

    it('links an organization to its page', () => {
      // Act
      renderReport()

      // Assert
      expect(
        screen.getByRole('link', { name: 'RET · Retail' }),
      ).toHaveAttribute('href', '/organizations/business-organizations/2')
    })
  })
})
