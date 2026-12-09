'use client'

import type { AreaConfig } from '@ant-design/charts'
import useTheme from '../../contexts/theme'
import { ChartCard } from '../metrics'
import { useChartRemountOnResize } from '@/src/hooks'
import { WorkItemProgressDailyRollupDto } from '@/src/services/api/wayd.schemas'
import WaydEmpty from '../wayd-empty'
import { getWorkStatusCategoryColorScale } from './work-status-category-colors'
import { theme } from 'antd'
import dayjs from 'dayjs'
import { Area } from '@/src/components/common/charts'

export interface WorkItemsCumulativeFlowChartProps {
  workItems: WorkItemProgressDailyRollupDto[]
  isLoading: boolean
  /**
   * Drops the card border and title — for a container that already names the
   * chart, such as a modal whose own title says the same thing.
   */
  embedded?: boolean
}

const WorkItemsCumulativeFlowChart = (
  props: WorkItemsCumulativeFlowChartProps,
) => {
  const { antDesignChartsTheme } = useTheme()
  const { token } = theme.useToken()
  const { ref, renderKey } = useChartRemountOnResize()

  const data = (() => {
    if (!props.workItems) return []

    const workItems = props.workItems

    const proposedData = workItems.map((item) => ({
      date: dayjs(item.date).toDate(),
      category: 'Proposed',
      value: item.proposed,
    }))

    const activeData = workItems.map((item) => ({
      date: dayjs(item.date).toDate(),
      category: 'Active',
      value: item.active,
    }))

    const doneData = workItems.map((item) => ({
      date: dayjs(item.date).toDate(),
      category: 'Done',
      value: item.done,
    }))

    return [...doneData, ...activeData, ...proposedData]
  })()

  const config = {
    // No `title`: `ChartCard` heads the chart, and G2 would draw a second one.
    theme: antDesignChartsTheme,
    // Without this the chart keeps G2's fixed default width and overflows its
    // card. Pairs with `useChartRemountOnResize`: `autoFit` re-fits only on a
    // window resize, not when the card's container changes width.
    autoFit: true,
    data: data,
    xField: 'date',
    yField: 'value',
    colorField: 'category',
    // Shared with the progress pie, so a category means the same color on both.
    scale: { color: getWorkStatusCategoryColorScale(token) },
    legend: {
      color: { layout: { justifyContent: 'center' }, itemMarker: 'square' },
    },
    stack: true,
  } as AreaConfig

  // The ref must stay on one wrapper across every state, or the observer
  // re-attaches mid-load and first measures a spinner's width.
  return (
    <ChartCard
      title={props.embedded ? undefined : 'Cumulative Flow'}
      loading={props.isLoading}
      embedded={props.embedded}
    >
      <div ref={ref}>
        {data.length === 0 ? (
          <WaydEmpty message="No work item data to display" />
        ) : (
          <Area key={renderKey} {...config} />
        )}
      </div>
    </ChartCard>
  )
}

export default WorkItemsCumulativeFlowChart
