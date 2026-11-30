'use client'

import { WaydGrid } from '@/src/components/common/wayd-grid'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import {
  KpiMeasurementSource,
  KpiMeasurementState,
  KpiMeasurementWindowDto,
  KpiRecalculation,
  KpiRecalculationChange,
} from '@/src/services/api/wayd.schemas'
import { Typography } from 'antd'
import { KpiMeasurementSourceTag } from '../kpi-status-tags'
import { describeMeasurementTime, formatKpiValue } from './kpi-format'

const { Paragraph, Text } = Typography

export interface KpiRecalculationChangesProps {
  recalculation: KpiRecalculation
  measurementWindow: KpiMeasurementWindowDto
  prefix?: string | null
  suffix?: string | null
}

/** Whether recalculating gives a value other than the one recorded. */
export const changesValue = (change: KpiRecalculationChange) =>
  change.newValue !== change.previousValue

/**
 * What a recalculation waiting for confirmation would do: each value that
 * changes, old beside new, with the settled ones the reason it asks.
 */
const KpiRecalculationChanges = ({
  recalculation,
  measurementWindow,
  prefix,
  suffix,
}: KpiRecalculationChangesProps) => {
  const changed = recalculation.changes.filter(changesValue)
  const finalCount = changed.filter(
    (c) => c.state === KpiMeasurementState.Final,
  ).length
  const provisionalCount = changed.length - finalCount

  const columns: ColumnDef<KpiRecalculationChange, any>[] = [
    {
      id: 'when',
      header: 'When',
      size: 170,
      accessorKey: 'periodEnd',
      cell: ({ row }) =>
        describeMeasurementTime(
          {
            periodStart: row.original.periodStart,
            periodEnd: row.original.periodEnd,
          },
          measurementWindow,
        ),
    },
    {
      id: 'state',
      header: 'State',
      size: 100,
      accessorFn: (c) => c.state ?? '',
      cell: ({ row }) => (
        <KpiMeasurementSourceTag
          measurement={{
            source: KpiMeasurementSource.System,
            state: row.original.state,
          }}
        />
      ),
    },
    {
      id: 'previous',
      header: 'Was',
      size: 100,
      accessorKey: 'previousValue',
      cell: ({ row }) =>
        formatKpiValue(row.original.previousValue, prefix, suffix),
    },
    {
      id: 'new',
      header: 'Becomes',
      size: 140,
      accessorFn: (c) => c.newValue,
      cell: ({ row }) =>
        row.original.newValue == null ? (
          <Text type="warning">Removed (no value)</Text>
        ) : (
          formatKpiValue(row.original.newValue, prefix, suffix)
        ),
    },
  ]

  return (
    <div>
      <Paragraph>
        {finalCount === 1
          ? '1 settled value changes'
          : `${finalCount} settled values change`}{' '}
        when computed from today&apos;s data
        {provisionalCount > 0 &&
          `, and ${provisionalCount} provisional ${provisionalCount === 1 ? 'value' : 'values'} with ${finalCount === 1 ? 'it' : 'them'}`}
        . Nothing has changed yet.
        {recalculation.skippedCorrected > 0 &&
          ` ${recalculation.skippedCorrected} corrected ${recalculation.skippedCorrected === 1 ? 'value is' : 'values are'} left alone.`}
      </Paragraph>
      <WaydGrid
        variant="simple"
        columns={columns}
        data={changed}
        getRowId={(c) => c.measurementId}
        minHeight={160}
      />
    </div>
  )
}

export default KpiRecalculationChanges
