'use client'

import { FC } from 'react'
import type { ColumnConfig } from '@ant-design/charts'
import { Flex } from 'antd'
import { ChartSkeleton } from '@/src/components/common/metrics'
import WaydEmpty from '../wayd-empty'
import useTheme from '../../contexts/theme'
import { WorkItemListDto } from '@/src/services/api/wayd.schemas'
import { Column } from '@/src/components/common/charts'
import {
  CycleTimeStatistic,
  cycleTimeStatistic,
} from './cycle-time-report.filtering'

export interface CycleTimeAnalysisChartProps {
  workItems: WorkItemListDto[]
  isLoading?: boolean
  /** What each bar shows of its items' cycle times; the average unless given. */
  statistic?: CycleTimeStatistic
}

interface ChartDataPoint {
  storyPointCategory: string
  cycleTime: number
  count: number
  sortOrder: number
}

export const CycleTimeAnalysisChart: FC<CycleTimeAnalysisChartProps> = ({
  workItems,
  isLoading = false,
  statistic = 'Average',
}) => {
  const { antDesignChartsTheme, token } = useTheme()

  const chartData = (() => {
    if (workItems.length === 0) {
      return []
    }

    const groupedByStoryPoints = workItems.reduce(
      (acc, item) => {
        const key =
          item.storyPoints !== undefined && item.storyPoints !== null
            ? item.storyPoints.toString()
            : 'No Story Points'

        if (!acc[key]) {
          acc[key] = []
        }
        acc[key].push(item)
        return acc
      },
      {} as Record<string, WorkItemListDto[]>,
    )

    const data: ChartDataPoint[] = Object.entries(groupedByStoryPoints).map(
      ([storyPointKey, items]) => {
        const cycleTime = cycleTimeStatistic(
          items.map((item) => item.cycleTime || 0),
          statistic,
        )

        // Numeric story points first, then "No Story Points"; "Overall" is added last.
        const isNoStoryPoints = storyPointKey === 'No Story Points'
        const sortOrder = isNoStoryPoints
          ? Number.MAX_SAFE_INTEGER
          : parseFloat(storyPointKey)

        return {
          storyPointCategory: storyPointKey,
          cycleTime: Math.round(cycleTime * 100) / 100,
          count: items.length,
          sortOrder,
        }
      },
    )

    const sortedData = data.sort((a, b) => a.sortOrder - b.sortOrder)

    const overall = cycleTimeStatistic(
      workItems.map((item) => item.cycleTime || 0),
      statistic,
    )

    sortedData.push({
      storyPointCategory: 'Overall',
      cycleTime: Math.round(overall * 100) / 100,
      count: workItems.length,
      sortOrder: Number.MAX_SAFE_INTEGER + 1,
    })

    return sortedData
  })()

  const config = {
    theme: antDesignChartsTheme,
    data: chartData,
    xField: 'storyPointCategory',
    yField: 'cycleTime',
    label: {
      text: (datum: ChartDataPoint) => `${datum.cycleTime.toFixed(2)}`,
      position: 'top' as const,
      style: {
        dy: -20,
      },
    },
    tooltip: {
      title: 'Story Points',
      items: [
        {
          name: `${statistic} Cycle Time`,
          field: 'cycleTime',
          valueFormatter: (value: number) => `${value} days`,
        },
        {
          name: 'Work Items',
          field: 'count',
        },
      ],
    },
    axis: {
      x: {
        title: 'Story Points',
      },
      y: {
        title: `${statistic} Cycle Time (Days)`,
      },
    },
    style: {
      fill: (datum: ChartDataPoint) => {
        if (datum.storyPointCategory === 'Overall') {
          return token.colorSuccess
        }
        if (datum.storyPointCategory === 'No Story Points') {
          return token.colorWarning
        }
        return token.colorPrimary
      },
    },
  } as ColumnConfig

  if (isLoading) {
    return <ChartSkeleton />
  }

  if (chartData.length === 0) {
    return <WaydEmpty message="No data available for chart" />
  }

  return (
    <Flex style={{ maxHeight: 350 }}>
      <Column {...(config as any)} />
    </Flex>
  )
}
