'use client'

import { FC, useState } from 'react'
import {
  Alert,
  DatePicker,
  Flex,
  InputNumber,
  Select,
  Skeleton,
  Space,
  Tooltip,
  Typography,
} from 'antd'
import { useGetTeamCycleTimeWorkItemsQuery } from '@/src/store/features/organizations/team-api'
import { useGetEmployeeCycleTimeWorkItemsQuery } from '@/src/store/features/organizations/employee-api'
import { WorkItemListDto } from '@/src/services/api/wayd.schemas'
import { useDebounce, useToday } from '@/src/hooks'
import { formErrorFeedback } from '@/src/utils/problem-details'
import {
  MetricSubjectTypes,
  useGetMetricSetQuery,
} from '@/src/store/features/common/metrics-api'
import {
  CalendarDate,
  parseCalendarDate,
  toCalendarDate,
  todayInZone,
} from '@/src/utils/calendar-date'
import {
  mergeCycleTimeReportStarts,
  teamCycleTimeStart,
} from './cycle-time-report.start'
import { CycleTimeAnalysisChart, WorkItemsGrid } from '.'
import {
  applyBalancedPercentileFilter,
  CycleTimeOutlierMethod,
  CycleTimeStatistic,
  applyForecastingPercentileFilter,
  getCycleTimeWorkItems,
  normalizePercentile,
  sortCycleTimeWorkItems,
} from './cycle-time-report.filtering'
import { isAfterToday, lastDays } from './cycle-time-report.dates'
import { InfoCircleOutlined } from '@ant-design/icons'

const { Title, Text } = Typography
const { RangePicker } = DatePicker

/** How the report opens, such as at a metric card's window and sampling; the user can change any of it. */
export interface CycleTimeReportStart {
  /** The done range, first and last day; left out, the API's default. */
  range?: [CalendarDate, CalendarDate]
  statistic?: CycleTimeStatistic
  /** The percentage of items kept, 1 to 100. */
  percentile?: number
  outlierMethod?: CycleTimeOutlierMethod
}

export interface CycleTimeReportProps {
  teamCode: string
  /** The team's id, whose metric set the report starts on. */
  teamId: string
  /** The team's time zone, which the started range ends today in; without one, the API chooses the range. */
  timeZone?: string | null
  /** Where a link opens the report; each setting it gives wins over the team's. */
  start?: CycleTimeReportStart
}

export interface EmployeeCycleTimeReportProps {
  employeeId: string
}

interface CycleTimeReportContentProps {
  source:
    | { type: 'team'; teamCode: string }
    | { type: 'employee'; employeeId: string }
  workItemsScope: string
  /** Names the zone the report's days are counted in, for the note under the grid. */
  timeZoneScope: string
  /** Column layout persistence key for the hosting page (see WaydGridProps). */
  persistStateKey?: string
  start?: CycleTimeReportStart
}

const CycleTimeReportContent: FC<CycleTimeReportContentProps> = ({
  source,
  workItemsScope,
  timeZoneScope,
  persistStateKey,
  start,
}) => {
  // Undefined until the user picks a range, unless the report opens at one: the API then chooses the default, in a zone only it knows.
  const [pickedRange, setPickedRange] = useState<
    [CalendarDate, CalendarDate] | undefined
  >(start?.range)
  const [chartWorkItems, setChartWorkItems] = useState<WorkItemListDto[]>([])
  const [percentileInputValue, setPercentileInputValue] = useState<number>(
    start?.percentile ?? 100,
  )
  const [method, setMethod] = useState<CycleTimeOutlierMethod>(
    start?.outlierMethod ?? 'Balanced',
  )
  const [statistic, setStatistic] = useState<CycleTimeStatistic>(
    start?.statistic ?? 'Average',
  )
  const percentile = useDebounce(percentileInputValue, 500)

  const [from, to] = pickedRange ?? []

  const teamQuery = useGetTeamCycleTimeWorkItemsQuery(
    {
      idOrCode: source.type === 'team' ? source.teamCode : '',
      from,
      to,
    },
    { skip: source.type !== 'team' },
  )

  const employeeQuery = useGetEmployeeCycleTimeWorkItemsQuery(
    {
      employeeId: source.type === 'employee' ? source.employeeId : '',
      from,
      to,
    },
    { skip: source.type !== 'employee' },
  )

  const activeQuery = source.type === 'team' ? teamQuery : employeeQuery
  // `data` keeps the last range's result while a new one loads, so the grid follows `isFetching`, not `isLoading`.
  const { data: report, isFetching, error, refetch } = activeQuery
  const workItemsData = report?.workItems

  const today = useToday(report?.timeZone)
  const shownRange = pickedRange ?? (report && [report.from, report.to])
  const donePresets = [30, 60, 90, 120, 180].map((days) => ({
    label: `Last ${days} Days`,
    value: lastDays(today, days),
  }))

  const cycleTimeItems = getCycleTimeWorkItems(workItemsData)

  const normalizedPercentile = normalizePercentile(percentile)

  const sortedCycleTimeItems =
    normalizedPercentile === 1 || normalizedPercentile === 0
      ? cycleTimeItems
      : sortCycleTimeWorkItems(cycleTimeItems)

  const filteredWorkItems = (() => {
    if (cycleTimeItems.length === 0) {
      return []
    }

    if (normalizedPercentile === 1) {
      return cycleTimeItems
    }
    if (normalizedPercentile === 0) {
      return []
    }

    if (method === 'Balanced') {
      return applyBalancedPercentileFilter(
        sortedCycleTimeItems,
        normalizedPercentile,
      )
    }

    return applyForecastingPercentileFilter(
      sortedCycleTimeItems,
      normalizedPercentile,
    )
  })()

  return (
    <Flex vertical>
      <Flex justify="space-between" align="start" wrap>
        <Space>
          <Title level={4} style={{ marginTop: 0 }}>
            Cycle Time Report
          </Title>
          <Tooltip
            title={
              <>
                Shows cycle time analysis for work items completed within the
                selected date range.
                {` ${workItemsScope}`} Work items that were never activated and
                that went straight to Done are excluded.
                <br />
                <br />
                The chart updates dynamically based on grid filters.
              </>
            }
          >
            <InfoCircleOutlined />
          </Tooltip>
        </Space>
        <Flex gap="16px" wrap>
          <Space>
            <Tooltip
              title={`Both days are included in full, in ${timeZoneScope}.`}
            >
              <Text>Done:</Text>
            </Tooltip>
            {/* Waits for the first range the API chose, unless that load failed. */}
            {shownRange || error ? (
              <RangePicker
                value={
                  shownRange && [
                    parseCalendarDate(shownRange[0]),
                    parseCalendarDate(shownRange[1]),
                  ]
                }
                onChange={(dates) => {
                  const [start, end] = dates ?? []
                  if (start && end)
                    setPickedRange([toCalendarDate(start), toCalendarDate(end)])
                }}
                disabledDate={(date) => isAfterToday(date, today)}
                presets={donePresets}
                format="YYYY-MM-DD"
                allowClear={false}
              />
            ) : (
              <Skeleton.Input active />
            )}
          </Space>
          <Space>
            <Tooltip title="Percentage of work items included in the calculation after outliers are removed.">
              <Text>Percentile:</Text>
            </Tooltip>
            <InputNumber
              min={0}
              max={100}
              precision={0}
              value={percentileInputValue}
              onChange={(value) => setPercentileInputValue(value ?? 100)}
              style={{ width: 90 }}
              suffix="%"
            />
          </Space>
          <Space>
            <Tooltip
              title={
                <>
                  Determines how outliers are identified and removed from cycle
                  time calculations.
                  <br />
                  <br />
                  Balanced: Provides a statistically balanced view of cycle time
                  and prevents extreme values from skewing averages.
                  <br />
                  <br />
                  Forecasting: Removes the slowest outliers from the dataset.
                </>
              }
            >
              <Text>Method:</Text>
            </Tooltip>
            <Select<CycleTimeOutlierMethod>
              value={method}
              onChange={setMethod}
              options={[
                { value: 'Balanced', label: 'Balanced' },
                { value: 'Forecasting', label: 'Forecasting' },
              ]}
              style={{ width: 120 }}
            />
          </Space>
          <Space>
            <Tooltip
              title={
                <>
                  What the chart shows of each group&apos;s cycle times.
                  <br />
                  <br />
                  Average: the mean, which a few slow items pull up.
                  <br />
                  <br />
                  Median: the middle item, which a few slow items barely move. A
                  cycle time KPI can take either.
                </>
              }
            >
              <Text>Statistic:</Text>
            </Tooltip>
            <Select<CycleTimeStatistic>
              aria-label="Statistic"
              value={statistic}
              onChange={setStatistic}
              options={[
                { value: 'Average', label: 'Average' },
                { value: 'Median', label: 'Median' },
              ]}
              style={{ width: 110 }}
            />
          </Space>
        </Flex>
      </Flex>
      {error ? (
        // The controls stay above it, so a refused range can be changed without reloading.
        <Alert
          type="error"
          showIcon
          title={
            formErrorFeedback(error, 'Error loading work items', {
              fieldNames: [],
            }).message
          }
        />
      ) : (
        <>
          {workItemsData !== undefined && (
            <CycleTimeAnalysisChart
              workItems={chartWorkItems}
              isLoading={isFetching}
              statistic={statistic}
            />
          )}
          {/* The chart tracks the grid's displayed rows — grid filters re-scope it. */}
          <WorkItemsGrid
            workItems={filteredWorkItems}
            isLoading={isFetching}
            refetch={refetch}
            showStats={true}
            onDisplayedRowsChange={setChartWorkItems}
            persistStateKey={persistStateKey}
          />
        </>
      )}
      {report && !error && (
        <Text type="secondary" style={{ fontSize: 12 }}>
          The date range is whole days in {timeZoneScope}, {report.timeZone}.
        </Text>
      )}
    </Flex>
  )
}

export const CycleTimeReport: FC<CycleTimeReportProps> = ({
  teamCode,
  teamId,
  timeZone,
  start,
}) => {
  const { data: metricSet, isLoading } = useGetMetricSetQuery(
    { subjectType: MetricSubjectTypes.Team, subjectId: teamId },
    { skip: !teamId },
  )

  // The controls take their first values on mount, so they wait for the set.
  // If it fails to load, the report opens without it.
  if (isLoading) return <Skeleton active />

  // Not `useToday`: this only sets the range the report opens at, which midnight must not move.
  const today = timeZone ? todayInZone(timeZone) : undefined

  return (
    <CycleTimeReportContent
      source={{ type: 'team', teamCode }}
      start={mergeCycleTimeReportStarts(
        start,
        teamCycleTimeStart(metricSet, today),
      )}
      workItemsScope="Shows work items owned by the selected team."
      timeZoneScope="the team's time zone at the end of the range"
      persistStateKey="team-cycle-time"
    />
  )
}

export const EmployeeCycleTimeReport: FC<EmployeeCycleTimeReportProps> = ({
  employeeId,
}) => {
  return (
    <CycleTimeReportContent
      source={{ type: 'employee', employeeId }}
      workItemsScope="Shows work items assigned to this employee."
      timeZoneScope="the system time zone"
      persistStateKey="employee-cycle-time"
    />
  )
}
