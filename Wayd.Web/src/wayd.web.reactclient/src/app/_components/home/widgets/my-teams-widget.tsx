'use client'

// From their files, not the folder's index, which would load the configure drawer.
import MetricSetCard from '@/src/components/common/metrics/metric-set/metric-set-card'
import { TEAM_VELOCITY } from '@/src/components/common/metrics/metric-set/metric-readings'
import ActiveTeamSprint from '@/src/components/common/planning/active-team-sprint'
import {
  Methodology,
  MyTeamSummaryResponse,
} from '@/src/services/api/wayd.schemas'
import { teamUrl } from '@/src/utils'
import { Flex, Typography } from 'antd'
import Link from 'next/link'
import { CSSProperties, FC } from 'react'
import WidgetCard, { WidgetEmpty, WidgetError } from '../widget-card'
import { HomeWidgetProps } from '../widget-registry'
import { showsBurnUp, TEAMS_HREF, useMyTeamsSummary } from './my-teams-tile'
import { plural } from './team-figures'
import styles from '../home.module.css'

const { Text } = Typography

const TeamHeader: FC<{ summary: MyTeamSummaryResponse }> = ({ summary }) => (
  <Flex justify="space-between" align="baseline" gap="small" wrap>
    <Link href={teamUrl(summary.team)}>
      <Text strong>{summary.team.name}</Text>
    </Link>
    {summary.methodology ? (
      <Text type="secondary">{summary.methodology}</Text>
    ) : null}
  </Flex>
)

/** The team of teams a team belongs to today, under its card. */
const PartOf: FC<{ summary: MyTeamSummaryResponse }> = ({ summary }) =>
  summary.partOf ? (
    <span className={styles.listItemMeta}>
      <Text type="secondary">
        Part of{' '}
        <Link href={teamUrl(summary.partOf)}>{summary.partOf.name}</Link>
      </Text>
    </span>
  ) : null

/** Fills its grid cell: the flex sizing a record's page uses would cap a lone card short of its row. */
const GRID_CARD: CSSProperties = { minWidth: 0 }

/**
 * The metrics the team's set marks for the home page, drawn as its overview
 * draws them. Velocity applies to a Kanban team only with a cadence, and is
 * read over its periods; a card that no longer applies shows no window.
 */
const TeamMetrics: FC<{ summary: MyTeamSummaryResponse }> = ({ summary }) => {
  const metrics = summary.metrics
  if (!metrics?.length) return null
  const isKanban = summary.methodology === Methodology.Kanban
  return (
    <div className={styles.teamMetrics}>
      {metrics.map(({ metric, value }) => (
        <MetricSetCard
          key={metric.code}
          metric={metric}
          value={value}
          periodNoun={
            metric.code === TEAM_VELOCITY && isKanban ? 'periods' : 'sprints'
          }
          cardStyle={GRID_CARD}
        />
      ))}
    </div>
  )
}

const TeamFooter: FC<{ summary: MyTeamSummaryResponse }> = ({ summary }) => {
  const { dependencies, openRiskCount } = summary
  if (!dependencies && openRiskCount == null) return null
  const href = teamUrl(summary.team)
  const needsAttention = dependencies
    ? dependencies.atRiskCount + dependencies.unhealthyCount
    : 0
  return (
    <span className={styles.listItemMeta}>
      {dependencies ? (
        <Link href={`${href}?section=dependency-management`}>
          {plural(dependencies.openCount, 'dependency', 'dependencies')}
          {needsAttention > 0 ? (
            <Text type="warning"> · {needsAttention} at risk</Text>
          ) : null}
        </Link>
      ) : null}
      {openRiskCount != null ? (
        <Link href={`${href}?section=risk-management`}>
          {plural(openRiskCount, 'open risk')}
        </Link>
      ) : null}
    </span>
  )
}

/**
 * One team: a Scrum team's running sprint, then the metrics the team chose for
 * the home page, with its dependencies and risks underneath.
 */
const TeamSection: FC<{
  summary: MyTeamSummaryResponse
  showBurnUp: boolean
}> = ({ summary, showBurnUp }) => {
  const isScrum = summary.methodology === Methodology.Scrum
  const activeSprint = summary.sprint?.activeSprint

  return (
    <div className={styles.teamSection}>
      {isScrum && activeSprint ? (
        // The sprint card's own title links to the team. It reads the sprint
        // again, so the header stands in should the sprint end in between.
        <ActiveTeamSprint
          teamId={summary.team.id}
          showTeamLink
          embedded
          showBurnUp={showBurnUp}
          fallback={<TeamHeader summary={summary} />}
        />
      ) : (
        <>
          <TeamHeader summary={summary} />
          {isScrum && summary.sprint ? (
            <Text type="secondary">
              No active sprint. The team&apos;s sprint appears here while it
              runs.
            </Text>
          ) : null}
        </>
      )}
      <TeamMetrics summary={summary} />
      <TeamFooter summary={summary} />
      <PartOf summary={summary} />
    </div>
  )
}

/**
 * A section for each team the caller is a member of directly. Teams of teams
 * have a widget of their own.
 */
const MyTeamsWidget: FC<HomeWidgetProps> = ({ title, settings }) => {
  const { data, isLoading, isError, isOnNoTeam } = useMyTeamsSummary()

  const body = () => {
    if (isError) return <WidgetError message="Could not load your teams." />
    if (isOnNoTeam || !data || data.teams.length === 0) {
      return (
        <WidgetEmpty message="You are not a member of a team. Your teams appear here once you join one." />
      )
    }
    return (
      <Flex vertical gap="middle">
        {data.teams.map((summary) => (
          <TeamSection
            key={summary.team.id}
            summary={summary}
            showBurnUp={showsBurnUp(settings)}
          />
        ))}
      </Flex>
    )
  }

  return (
    <WidgetCard
      title={title}
      viewAllHref={TEAMS_HREF}
      loading={isLoading}
      failed={isError}
      empty={isOnNoTeam || !data || data.teams.length === 0}
      emptySummary="Not on a team"
    >
      {body()}
    </WidgetCard>
  )
}

export default MyTeamsWidget
