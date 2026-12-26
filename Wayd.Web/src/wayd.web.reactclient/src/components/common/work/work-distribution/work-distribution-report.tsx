'use client'

import { InfoCircleOutlined } from '@ant-design/icons'
import {
  Alert,
  DatePicker,
  Flex,
  Segmented,
  Space,
  Spin,
  Tabs,
  Typography,
  theme,
} from 'antd'
import type { TimeRangePickerProps } from 'antd'
import { Dayjs } from 'dayjs'
import { FC, ReactNode, useState } from 'react'
import {
  TeamRelationships,
  WorkDistributionDimension,
  WorkDistributionMeasure,
  TeamWorkDistributionDto,
  ThemeCounting,
  UnestimatedHandling,
} from '@/src/services/api/wayd.schemas'
import { useFeatureFlag } from '@/src/hooks'
import { useGetTeamWorkDistributionQuery } from '@/src/store/features/organizations/team-api'
import { parseCalendarDate, todayInZone } from '@/src/utils/calendar-date'
import {
  apiErrorMessage,
  toApiResponseError,
} from '@/src/utils/problem-details'
import { METRIC_CARD_FLEX, MetricCard } from '../../metrics'
import WaydTooltip from '../../wayd-tooltip'
import WaydEmpty from '../../wayd-empty'
import WorkDistributionBreakdown from './work-distribution-breakdown'
import {
  DIMENSION_LABELS,
  MEASURE_LABELS,
  measureTooltip,
  formatAmount,
  formatShare,
  groupSwatches,
} from './work-distribution-formatting'
import WorkDistributionLeftOut from './work-distribution-left-out'
import WorkDistributionOverTime from './work-distribution-over-time'
import WorkDistributionOwnerChanges from './work-distribution-owner-changes'
import WorkDistributionTeamMatrix from './work-distribution-team-matrix'

const { Title, Text } = Typography
const { RangePicker } = DatePicker

type WorkDistributionView = 'breakdown' | 'teams' | 'time'

const DATE_FORMAT = 'YYYY-MM-DD'

/** A year with room for a leap day, both ends inclusive; the API rejects longer ranges. */
const MAX_RANGE_DAYS = 366

/**
 * Today in `timeZone`, as a picker value. Without one, UTC stands in for the
 * system time zone the API uses, which the client cannot read, until a report
 * names it.
 */
const todayFor = (timeZone: string | undefined) =>
  parseCalendarDate(todayInZone(timeZone ?? 'UTC'))

/** Completed work only, so ranges end yesterday: today is not over. */
const yesterdayFor = (timeZone: string | undefined) =>
  todayFor(timeZone).subtract(1, 'day')

const lastQuarter = (timeZone: string | undefined): [Dayjs, Dayjs] => {
  const today = todayFor(timeZone)
  const start = today
    .startOf('month')
    .subtract((today.month() % 3) + 3, 'month')
  return [start, start.add(2, 'month').endOf('month').startOf('day')]
}

const rangePresets = (
  timeZone: string | undefined,
): TimeRangePickerProps['presets'] => {
  const yesterday = () => yesterdayFor(timeZone)
  return [
    {
      label: 'Last 30 days',
      value: () => [yesterday().subtract(29, 'day'), yesterday()],
    },
    {
      label: 'Last 90 days',
      value: () => [yesterday().subtract(89, 'day'), yesterday()],
    },
    { label: 'Last quarter', value: () => lastQuarter(timeZone) },
    {
      label: 'Last 6 months',
      value: () => [
        yesterday().subtract(6, 'month').add(1, 'day'),
        yesterday(),
      ],
    },
    {
      label: 'Last 12 months',
      value: () => [
        yesterday().subtract(12, 'month').add(1, 'day'),
        yesterday(),
      ],
    },
  ]
}

/** The API's validation messages, when the request was rejected as invalid. */
const validationMessages = (error: unknown): string[] =>
  Object.values(toApiResponseError(error)?.errors ?? {}).flat()

export interface WorkDistributionSettings {
  range: [Dayjs, Dayjs]
  dimension: WorkDistributionDimension
  measure: WorkDistributionMeasure
  unestimated: UnestimatedHandling
  themeCounting: ThemeCounting
  teamRelationships: TeamRelationships
}

export interface WorkDistributionReportViewProps {
  distribution?: TeamWorkDistributionDto
  isLoading: boolean
  error?: unknown
  settings: WorkDistributionSettings
  onSettingsChange: (settings: WorkDistributionSettings) => void
  /** A team of teams rolls up the teams beneath it, which the By Team view breaks out. */
  isTeamOfTeams: boolean
  /** Whether work can be allocated by business organization, which only exists with its feature on. */
  offersBusinessOrganizations: boolean
  /**
   * The team's time zone, which decides what today is until the report says
   * which zone it used (the system time zone for a team without one).
   */
  timeZone?: string
}

const SummaryCards: FC<{
  distribution?: TeamWorkDistributionDto
  measure: WorkDistributionMeasure
  loading: boolean
}> = ({ distribution, measure, loading }) => {
  const summary = distribution?.summary
  const card = (
    title: string,
    value: ReactNode,
    secondary?: ReactNode,
    tooltip?: string,
  ) => (
    <MetricCard
      key={title}
      title={title}
      value={value as number | string}
      secondaryValue={secondary}
      tooltip={tooltip}
      loading={loading}
      cardStyle={METRIC_CARD_FLEX}
    />
  )

  const noProject = card(
    'No Project',
    summary ? formatShare(summary.noProjectShare) : '',
    summary && `${summary.noProjectItems} items`,
    'Work whose item and parents link to no project.',
  )
  const linked = card(
    'Linked to a Project',
    summary ? formatShare(100 - summary.noProjectShare) : '',
    summary && `${summary.itemsCompleted - summary.noProjectItems} items`,
  )

  if (measure === WorkDistributionMeasure.StoryPoints) {
    const unestimated = summary
      ? summary.itemsInPointSizedTeams - summary.estimatedItems
      : 0
    const excluded = summary?.excludedTeams ?? []
    return (
      <>
        {card(
          'Story Points',
          summary
            ? formatAmount(summary.storyPoints + summary.filledStoryPoints)
            : '',
          summary &&
            (summary.filledItems > 0
              ? `Includes ${formatAmount(summary.filledStoryPoints)} filled in for ${summary.filledItems} items`
              : `${unestimated} unestimated items left out`),
        )}
        {card(
          'Estimated',
          summary && summary.itemsInPointSizedTeams > 0
            ? formatShare(
                (summary.estimatedItems / summary.itemsInPointSizedTeams) * 100,
              )
            : '—',
          summary &&
            `${summary.estimatedItems} of ${summary.itemsInPointSizedTeams} items in point-sized teams`,
          'Items with story points, among teams that size in story points. An estimate of 0 counts as estimated.',
        )}
        {card(
          'Teams Included',
          summary
            ? `${summary.teamsIncluded - excluded.length} of ${summary.teamsIncluded}`
            : '',
          excluded.length > 0
            ? `${excluded.map((t) => t.name).join(', ')} ${excluded.length === 1 ? "doesn't" : "don't"} size in points`
            : summary && 'Every team sizes in points',
        )}
        {linked}
        {noProject}
      </>
    )
  }

  return (
    <>
      {card(
        'Work Items Completed',
        summary ? formatAmount(summary.itemsCompleted) : '',
        measure === WorkDistributionMeasure.TeamEffort
          ? 'Every team counts, in its own sizing'
          : undefined,
      )}
      {card(
        'Story Points',
        summary ? formatAmount(summary.storyPoints) : '',
        summary &&
          `${summary.estimatedItems} of ${summary.itemsInPointSizedTeams} items estimated`,
      )}
      {card(
        'Teams Included',
        summary ? formatAmount(summary.teamsIncluded) : '',
      )}
      {linked}
      {noProject}
    </>
  )
}

/** On a single team the choice decides only the owner, so it is explained by that alone. */
const relationshipsTooltip = (isTeamOfTeams: boolean, withOwner: boolean) =>
  isTeamOfTeams
    ? `Historical counts each item where its team was on the day it was done${withOwner ? ', under the owner it had then' : ''}. Current counts all the work of the teams that are here now, even from before they joined${withOwner ? ", under today's owner" : ''}. A closed team stays in the last team of teams it was in.`
    : "Historical puts each item under the business organization that owned the team on the day it was done. Current puts everything under today's owner, or for a closed team, the owner of the last team of teams it was in."

export const WorkDistributionReportView: FC<
  WorkDistributionReportViewProps
> = ({
  distribution,
  isLoading,
  error,
  settings,
  onSettingsChange,
  isTeamOfTeams,
  offersBusinessOrganizations,
  timeZone,
}) => {
  const { token } = theme.useToken()
  const [view, setView] = useState<WorkDistributionView>('breakdown')
  const zone = distribution?.timeZone ?? timeZone
  const set = (change: Partial<WorkDistributionSettings>) =>
    onSettingsChange({ ...settings, ...change })

  const { dimension, measure } = settings
  // While a new request runs the report still shows the last one, so its results are described by what it holds
  // rather than by the settings.
  const shownDimension = distribution?.dimension ?? dimension
  const overlapping =
    shownDimension === WorkDistributionDimension.StrategicTheme &&
    settings.themeCounting === ThemeCounting.CountFully
  const swatches = distribution ? groupSwatches(distribution.groups, token) : []
  const activeView = !isTeamOfTeams && view === 'teams' ? 'breakdown' : view

  const content = (() => {
    if (!distribution) return <Spin />
    if (distribution.summary.itemsCompleted === 0)
      return <WaydEmpty message="No completed work in this date range" />

    switch (activeView) {
      case 'teams':
        return (
          <WorkDistributionTeamMatrix
            distribution={distribution}
            dimension={shownDimension}
            measure={measure}
          />
        )
      case 'time':
        return (
          <WorkDistributionOverTime
            distribution={distribution}
            swatches={swatches}
            dimension={shownDimension}
          />
        )
      default:
        return (
          <WorkDistributionBreakdown
            distribution={distribution}
            swatches={swatches}
            dimension={shownDimension}
            measure={measure}
            overlapping={overlapping}
            showContributor={isTeamOfTeams}
          />
        )
    }
  })()

  return (
    <Flex vertical gap="middle">
      <Space>
        <Title level={4} style={{ margin: 0 }}>
          Work Distribution
        </Title>
        <WaydTooltip
          title={
            isTeamOfTeams
              ? 'Where the work completed by this team of teams, and every team beneath it, went.'
              : "Where the team's completed work went."
          }
          helpCursor
        >
          <InfoCircleOutlined />
        </WaydTooltip>
      </Space>

      <Flex gap="middle" wrap align="center">
        <Space>
          <Text type="secondary">Completed</Text>
          <RangePicker
            allowClear={false}
            value={settings.range}
            presets={rangePresets(zone)}
            // Once one end is picked, the other can be at most a year away, as the API allows.
            disabledDate={(date, { from }) =>
              date.isAfter(todayFor(zone), 'day') ||
              (!!from && Math.abs(date.diff(from, 'day')) + 1 > MAX_RANGE_DAYS)
            }
            onChange={(range) =>
              range?.[0] && range[1] && set({ range: [range[0], range[1]] })
            }
          />
        </Space>
        <Space>
          <Text type="secondary">Measure</Text>
          <WaydTooltip title={measureTooltip(isTeamOfTeams)}>
            <Segmented<WorkDistributionMeasure>
              value={measure}
              onChange={(value) => set({ measure: value })}
              options={Object.values(WorkDistributionMeasure)
                // With one team there is nothing to combine: effort would repeat that team's own sizing.
                .filter(
                  (value) =>
                    isTeamOfTeams ||
                    value !== WorkDistributionMeasure.TeamEffort,
                )
                .map((value) => ({
                  value,
                  label: MEASURE_LABELS[value],
                }))}
            />
          </WaydTooltip>
        </Space>
      </Flex>

      <Flex gap="middle" wrap align="center">
        <Space>
          <Text type="secondary">Allocate by</Text>
          <Segmented<WorkDistributionDimension>
            value={dimension}
            onChange={(value) => set({ dimension: value })}
            options={Object.values(WorkDistributionDimension)
              .filter(
                (value) =>
                  offersBusinessOrganizations ||
                  value !== WorkDistributionDimension.BusinessOrganization,
              )
              .map((value) => ({
                value,
                label: DIMENSION_LABELS[value],
              }))}
          />
        </Space>
        {measure !== WorkDistributionMeasure.Count && (
          <Space>
            <Text type="secondary">Unestimated items</Text>
            <Segmented<UnestimatedHandling>
              value={settings.unestimated}
              onChange={(value) => set({ unestimated: value })}
              options={[
                { value: UnestimatedHandling.Exclude, label: 'Exclude' },
                {
                  value: UnestimatedHandling.TeamAverage,
                  label: 'Use team average',
                },
              ]}
            />
          </Space>
        )}
        {dimension === WorkDistributionDimension.StrategicTheme && (
          <Space>
            <Text type="secondary">Several themes</Text>
            <Segmented<ThemeCounting>
              value={settings.themeCounting}
              onChange={(value) => set({ themeCounting: value })}
              options={[
                { value: ThemeCounting.SplitEvenly, label: 'Split evenly' },
                {
                  value: ThemeCounting.CountFully,
                  label: 'Count fully in each',
                },
              ]}
            />
          </Space>
        )}
        {(isTeamOfTeams ||
          dimension === WorkDistributionDimension.BusinessOrganization) && (
          <Space>
            <Text type="secondary">Team relationships</Text>
            <WaydTooltip
              title={relationshipsTooltip(
                isTeamOfTeams,
                offersBusinessOrganizations,
              )}
            >
              <Segmented<TeamRelationships>
                value={settings.teamRelationships}
                onChange={(value) => set({ teamRelationships: value })}
                options={[
                  { value: TeamRelationships.Historical, label: 'Historical' },
                  { value: TeamRelationships.Current, label: 'Current' },
                ]}
              />
            </WaydTooltip>
          </Space>
        )}
      </Flex>

      {error ? (
        <Alert
          type="error"
          showIcon
          title="The work distribution report could not be loaded."
          description={
            validationMessages(error).length === 0 ? (
              apiErrorMessage(error, '')
            ) : (
              <ul style={{ margin: 0, paddingInlineStart: 20 }}>
                {validationMessages(error).map((message) => (
                  <li key={message}>{message}</li>
                ))}
              </ul>
            )
          }
        />
      ) : (
        <>
          <Flex gap="middle" wrap>
            <SummaryCards
              distribution={distribution}
              measure={measure}
              loading={isLoading && !distribution}
            />
          </Flex>

          <WorkDistributionLeftOut leftOut={distribution?.leftOut} />

          {distribution &&
            shownDimension ===
              WorkDistributionDimension.BusinessOrganization && (
              <WorkDistributionOwnerChanges
                changes={distribution.ownerChanges}
                relationships={distribution.teamRelationships}
              />
            )}

          <Tabs
            activeKey={activeView}
            onChange={(key) => setView(key as WorkDistributionView)}
            items={[
              { key: 'breakdown', label: 'Breakdown' },
              ...(isTeamOfTeams ? [{ key: 'teams', label: 'By Team' }] : []),
              { key: 'time', label: 'Over Time' },
            ]}
          />
          <Spin spinning={isLoading && !!distribution}>{content}</Spin>
          {shownDimension === WorkDistributionDimension.StrategicTheme && (
            <Text type="secondary" style={{ fontSize: 12 }}>
              A project uses its own themes, or its program&apos;s when it has
              none.
              {settings.themeCounting === ThemeCounting.SplitEvenly &&
                ' Work on a project with several themes is split evenly between them.'}
            </Text>
          )}
          {shownDimension ===
            WorkDistributionDimension.BusinessOrganization && (
            <Text type="secondary" style={{ fontSize: 12 }}>
              Work is under the owner of the team that did it. A team with no
              owner set belongs to the top of the business organization tree.
              Organizations have their present names.
            </Text>
          )}
          {measure === WorkDistributionMeasure.TeamEffort && (
            <Text type="secondary" style={{ fontSize: 12 }}>
              Each team&apos;s split is measured in its own sizing method —
              story points, effort, size, or items for teams that size by count,
              as each sized on the day the work was done — then combined by
              share of completed items, so the percentages never add estimates
              in different units. Story point totals are still plain sums across
              teams.
            </Text>
          )}
          {distribution && (
            <Text type="secondary" style={{ fontSize: 12 }}>
              The date range and periods are whole days in the{' '}
              {isTeamOfTeams ? "team of teams'" : "team's"} time zone,{' '}
              {distribution.timeZone} at the end of the range.
            </Text>
          )}
        </>
      )}
    </Flex>
  )
}

export interface WorkDistributionReportProps {
  teamType: 'team' | 'team-of-teams'
  teamCode: string
  /** The time zone of the team's, or the team of teams', current operating model. */
  timeZone?: string
}

const defaultSettings = (
  timeZone: string | undefined,
): WorkDistributionSettings => ({
  range: [yesterdayFor(timeZone).subtract(89, 'day'), yesterdayFor(timeZone)],
  dimension: WorkDistributionDimension.Portfolio,
  measure: WorkDistributionMeasure.Count,
  unestimated: UnestimatedHandling.Exclude,
  themeCounting: ThemeCounting.SplitEvenly,
  teamRelationships: TeamRelationships.Historical,
})

export const WorkDistributionReport: FC<WorkDistributionReportProps> = ({
  teamType,
  teamCode,
  timeZone,
}) => {
  const [chosen, setSettings] = useState<WorkDistributionSettings>(() =>
    defaultSettings(timeZone),
  )
  const { isEnabled: offersBusinessOrganizations } = useFeatureFlag(
    'business-organizations',
  )
  // The API refuses the dimension once the feature is turned off, which can happen while it is chosen.
  const settings: WorkDistributionSettings =
    chosen.dimension === WorkDistributionDimension.BusinessOrganization &&
    !offersBusinessOrganizations
      ? { ...chosen, dimension: WorkDistributionDimension.Portfolio }
      : chosen

  const { data, isFetching, error } = useGetTeamWorkDistributionQuery({
    teamType,
    teamIdOrCode: teamCode,
    from: settings.range[0].format(DATE_FORMAT),
    to: settings.range[1].format(DATE_FORMAT),
    dimension: settings.dimension,
    measure: settings.measure,
    unestimated: settings.unestimated,
    themeCounting: settings.themeCounting,
    teamRelationships: settings.teamRelationships,
  })

  return (
    <WorkDistributionReportView
      distribution={data}
      isLoading={isFetching}
      error={error}
      settings={settings}
      onSettingsChange={setSettings}
      isTeamOfTeams={teamType === 'team-of-teams'}
      offersBusinessOrganizations={offersBusinessOrganizations}
      timeZone={timeZone}
    />
  )
}

export default WorkDistributionReport
