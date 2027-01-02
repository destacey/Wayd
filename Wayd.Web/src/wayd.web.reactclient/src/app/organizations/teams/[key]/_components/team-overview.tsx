'use client'

import { WaydEmpty } from '@/src/components/common'
import { METRIC_CARD_FLEX, MetricCard } from '@/src/components/common/metrics'
import ActiveTeamSprint from '@/src/components/common/planning/active-team-sprint'
// From its file, not the folder's index, which would load the configure drawer with every metric card.
import MetricSetSection from '@/src/components/common/metrics/metric-set/metric-set-section'
import { TEAM_VELOCITY } from '@/src/components/common/metrics/metric-set/metric-readings'
import TeamMemberCard from '@/src/app/organizations/teams/_components/team-member-card'
import { caseInsensitiveCompare } from '@/src/components/common/wayd-grid'
import {
  MetricSetMetricDto,
  Methodology,
  TeamDetailsDto,
} from '@/src/services/api/wayd.schemas'
import LoadFailedAlert, {
  loadFailed,
} from '@/src/components/common/load-failed-alert'
import { toApiResponseError } from '@/src/utils/problem-details'
import { MetricSubjectTypes } from '@/src/store/features/common/metrics-api'
import {
  useGetTeamBacklogCountQuery,
  useGetTeamDependenciesQuery,
  useGetTeamRisksQuery,
} from '@/src/store/features/organizations/team-api'
import { useGetTeamMembersQuery } from '@/src/store/features/organization/team-members-api'
import { useGetTeamCapacityQuery } from '@/src/store/features/organization/team-capacity-api'
import {
  cycleTimeReadingStart,
  cycleTimeReportStartParams,
  TEAM_CYCLE_TIME,
} from '@/src/components/common/work/cycle-time-report.start'
import {
  metricWindowStartParams,
  TEAM_PREDICTABILITY,
  TEAM_SAY_DO,
} from '@/src/components/common/work/team-metric-window.start'
import { useToday } from '@/src/hooks'
import { Card, Col, Flex, Row, Skeleton, Typography } from 'antd'
import { useMemo } from 'react'

const { Text } = Typography

// The team metrics a card can lead from to the report behind it, by code.
const VELOCITY = TEAM_VELOCITY
const SPRINT_METRICS = new Set([VELOCITY, TEAM_PREDICTABILITY, TEAM_SAY_DO])
const CYCLE_TIME_METRICS = new Set([
  TEAM_CYCLE_TIME,
  'work.team-oldest-item-age',
])

export interface TeamOverviewProps {
  team: TeamDetailsDto
  /** Whether the team has ever run Scrum, so it may have sprints to measure. */
  hasEverBeenScrum?: boolean
  /**
   * Navigates to a section by id, so section ids stay defined on the page,
   * with any parameters saying how it opens.
   */
  onNavigateToSection: (
    sectionId: string,
    params?: Record<string, string>,
  ) => void
  /** Whether capacity management is on, which the Capacity tile reports on. */
  capacityEnabled?: boolean
  /** Whether the page's Configure Metrics action has opened the metrics drawer. */
  configuringMetrics?: boolean
  /** Called when the metrics drawer closes. */
  onMetricsConfigured?: () => void
}

/**
 * What the team is working on, at a glance.
 *
 * The backlog tile reads a count, which the API takes by the backlog list's own
 * rule and the store keeps in step with the list. The other tiles count what
 * their sections' own queries return.
 */
const TeamOverview = ({
  team,
  hasEverBeenScrum,
  onNavigateToSection,
  capacityEnabled = false,
  configuringMetrics = false,
  onMetricsConfigured,
}: TeamOverviewProps) => {
  const { data: members, isLoading: membersLoading } = useGetTeamMembersQuery(
    { teamId: team.id },
    { skip: !team.id },
  )

  const backlogQuery = useGetTeamBacklogCountQuery(team.id, {
    skip: !team.id,
  })
  const backlogCount = backlogQuery.data ?? 0
  // Someone who may not see work items gets no backlog tile, not an error.
  const backlogFailed =
    backlogQuery.data === undefined &&
    loadFailed(backlogQuery) &&
    toApiResponseError(backlogQuery.error)?.status !== 403
  const backlogLoading = backlogQuery.isLoading && !backlogFailed

  const { data: dependencies, isLoading: dependenciesLoading } =
    useGetTeamDependenciesQuery(team.id, { skip: !team.id })

  const { data: risks, isLoading: risksLoading } = useGetTeamRisksQuery(
    { id: team.id, includeClosed: false, enabled: true },
    { skip: !team.id },
  )

  // Today in the team's own time zone, as the Capacity tab reads it, so the
  // tile and the tab agree on which allocations are current.
  const timeZone = team.operatingModel?.timeZone
  const today = useToday(timeZone)

  // `isFetching` rather than `isLoading`, which is true only on the first
  // load: when the date rolls over, `currentData` empties while the new day
  // loads, and the tile would vanish instead of showing its skeleton.
  const capacityQuery = useGetTeamCapacityQuery(
    { teamId: team.id, teamType: 'Team', from: today, to: today },
    { skip: !capacityEnabled || !team.id },
  )
  const capacity = capacityQuery.currentData
  const capacityFailed =
    capacityEnabled && !capacity && loadFailed(capacityQuery)
  const capacityLoading =
    capacityQuery.isFetching && !capacity && !capacityFailed

  const sortedMembers = useMemo(
    () =>
      [...(members ?? [])].sort((a, b) =>
        caseInsensitiveCompare(a.employee.name, b.employee.name),
      ),
    [members],
  )

  const dependencyCount = dependencies?.length ?? 0
  const riskCount = risks?.length ?? 0
  // A one-day range returns only the allocations in effect that day, so their
  // percentages add up to today's full-time equivalents. Rounded to the one
  // decimal shown, so a 1–4% allocation hides the tile rather than reading 0.0.
  const allocatedPercent = (capacity?.people ?? [])
    .flatMap((p) => p.allocations)
    .reduce((sum, a) => sum + a.percent, 0)
  const fte = Math.round(allocatedPercent / 10) / 10

  const isScrum = team.operatingModel?.methodology === Methodology.Scrum
  // A Kanban team with a cadence has a Velocity report over its periods.
  const hasCadence =
    team.operatingModel?.methodology === Methodology.Kanban &&
    !!team.operatingModel?.cadenceWeeks

  // A sprint metric or velocity card opens its report at its own window, and
  // cycle time at its window and sampling, so the two show the same figure.
  // Oldest item age opens the Cycle Time report at its default.
  const reportStart = (
    metric: MetricSetMetricDto,
    section: string,
  ): Record<string, string> | undefined => {
    if (section !== 'cycle-time-report') return metricWindowStartParams(metric)
    if (metric.code !== TEAM_CYCLE_TIME || !metric.window) return undefined
    return cycleTimeReportStartParams(
      cycleTimeReadingStart(metric, timeZone ? today : undefined),
    )
  }

  // A card leads to the report it summarises, where the team has one.
  const openMetric = (metric: MetricSetMetricDto) => {
    const section =
      // Velocity is read over cadence periods for a Kanban team with a cadence,
      // the only Kanban team it applies to, as the server's calculator decides.
      metric.code === VELOCITY && hasCadence
        ? 'velocity'
        : SPRINT_METRICS.has(metric.code) && hasEverBeenScrum
          ? 'sprint-metrics'
          : CYCLE_TIME_METRICS.has(metric.code)
            ? 'cycle-time-report'
            : undefined
    return section
      ? () => onNavigateToSection(section, reportStart(metric, section))
      : undefined
  }

  return (
    <Flex vertical gap="large">
      {backlogFailed && (
        <LoadFailedAlert
          query={backlogQuery}
          title="Failed to load the backlog count."
        />
      )}
      {capacityFailed && (
        <LoadFailedAlert
          query={capacityQuery}
          title="Failed to load the capacity."
        />
      )}
      {/* Tiles that would only ever read zero are omitted — an overview should
          carry facts, not absences. */}
      {/* A wrapping row rather than a 24-column grid: up to five tiles show,
          which no column span divides evenly. */}
      <Flex wrap gap={16}>
        <MetricCard
          title="Members"
          value={sortedMembers.length}
          loading={membersLoading}
          onClick={() => onNavigateToSection('members')}
          cardStyle={METRIC_CARD_FLEX}
        />
        {capacityEnabled && (capacityLoading || fte > 0) && (
          <MetricCard
            title="Capacity"
            value={fte}
            precision={1}
            suffix="FTE"
            tooltip="The time allocated to the team today, in full-time equivalents: an allocation of 100% is one."
            loading={capacityLoading}
            onClick={() => onNavigateToSection('capacity')}
            cardStyle={METRIC_CARD_FLEX}
          />
        )}
        {(backlogLoading || backlogCount > 0) && (
          <MetricCard
            title="Backlog"
            value={backlogCount}
            loading={backlogLoading}
            onClick={() => onNavigateToSection('backlog')}
            cardStyle={METRIC_CARD_FLEX}
          />
        )}
        {(dependenciesLoading || dependencyCount > 0) && (
          <MetricCard
            title="Dependencies"
            value={dependencyCount}
            loading={dependenciesLoading}
            onClick={() => onNavigateToSection('dependency-management')}
            cardStyle={METRIC_CARD_FLEX}
          />
        )}
        {(risksLoading || riskCount > 0) && (
          <MetricCard
            title="Open Risks"
            value={riskCount}
            loading={risksLoading}
            onClick={() => onNavigateToSection('risk-management')}
            cardStyle={METRIC_CARD_FLEX}
          />
        )}
      </Flex>

      <MetricSetSection
        subject={{ subjectType: MetricSubjectTypes.Team, subjectId: team.id }}
        periodNounFor={(code) =>
          code === VELOCITY && hasCadence ? 'periods' : 'sprints'
        }
        onOpenMetric={openMetric}
        configuring={configuringMetrics}
        onConfigured={onMetricsConfigured}
      />

      {/* Only Scrum teams run sprints, so a Kanban team gets no empty card. */}
      {isScrum && team.operatingModel && (
        <Flex vertical gap="small">
          <Text strong style={{ fontSize: 14 }}>
            Current Sprint
          </Text>
          <ActiveTeamSprint teamId={team.id} />
        </Flex>
      )}

      <Flex vertical gap="small">
        <Text strong style={{ fontSize: 14 }}>
          Members
        </Text>
        {membersLoading ? (
          <Card size="small">
            <Skeleton active paragraph={{ rows: 2 }} title={false} />
          </Card>
        ) : sortedMembers.length === 0 ? (
          <Card size="small">
            <WaydEmpty message="No members assigned." />
          </Card>
        ) : (
          // Cards rather than rows: a person is scanned by face and name, and
          // the card carries the avatar, job title and roles together.
          <Row gutter={[12, 12]}>
            {sortedMembers.map((m) => (
              <Col key={m.employee.id} xs={24} sm={12} lg={8} xxl={6}>
                <TeamMemberCard member={m} />
              </Col>
            ))}
          </Row>
        )}
      </Flex>
    </Flex>
  )
}

export default TeamOverview
