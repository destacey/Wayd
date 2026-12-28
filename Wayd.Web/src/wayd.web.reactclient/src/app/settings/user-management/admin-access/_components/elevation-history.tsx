'use client'

import { useState } from 'react'
import { DatePicker, Flex, Select } from 'antd'
import type { TimeRangePickerProps } from 'antd'
import dayjs, { type Dayjs } from 'dayjs'
import {
  WaydGrid,
  WaydGridPager,
  useGridPaging,
} from '@/src/components/common/wayd-grid'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import type { ElevationArea } from '@/src/services/api/wayd.schemas'
import {
  useGetElevationHistoryFiltersQuery,
  useGetElevationHistoryQuery,
} from '@/src/store/features/user-management/access-elevations-api'
import { toInstant } from '@/src/utils/instant'
import { LIVE_QUERY } from './live-query'
import { personName } from './recorded-elevation'
import { pastElevationColumns } from './recorded-elevation-columns'

const { RangePicker } = DatePicker

const lastDays = (days: number) => (): [Dayjs, Dayjs] => [
  dayjs().subtract(days - 1, 'day'),
  dayjs(),
]

const RANGE_PRESETS: TimeRangePickerProps['presets'] = [
  { label: 'Last 7 days', value: lastDays(7) },
  { label: 'Last 30 days', value: lastDays(30) },
  { label: 'Last 90 days', value: lastDays(90) },
]

interface HistoryFilter {
  userId?: string
  area?: ElevationArea
  days?: [Dayjs, Dayjs]
}

export interface ElevationHistoryProps {
  canViewUsers: boolean
  /** Reloads who has access on, so that nobody whose access just ended is in both lists. */
  onRefresh: () => void
}

/** Everyone's admin access that has ended, paged and filtered by the server. */
const ElevationHistory = ({
  canViewUsers,
  onRefresh,
}: ElevationHistoryProps) => {
  const [filter, setFilter] = useState<HistoryFilter>({})
  const paging = useGridPaging()
  const optionsQuery = useGetElevationHistoryFiltersQuery(undefined, LIVE_QUERY)
  const { data: options } = optionsQuery

  const historyQuery = useGetElevationHistoryQuery(
    {
      userId: filter.userId,
      area: filter.area,
      // Whole days in the viewer's own calendar; the end is exclusive.
      from: filter.days && toInstant(filter.days[0].startOf('day')),
      to: filter.days && toInstant(filter.days[1].add(1, 'day').startOf('day')),
      page: paging.page,
      pageSize: paging.pageSize,
    },
    LIVE_QUERY,
  )
  const {
    data: lastHistory,
    currentData: history,
    isFetching,
    refetch,
  } = historyQuery
  const failed = loadFailed(historyQuery)

  paging.keepInRange(lastHistory?.totalPages)

  const changeFilter = (change: HistoryFilter) => {
    setFilter((current) => ({ ...current, ...change }))
    paging.resetPage()
  }

  const refresh = () => {
    onRefresh()
    optionsQuery.refetch()
    refetch()
  }

  const isFiltered = !!(filter.userId || filter.area || filter.days)

  return (
    <>
      <Flex gap="small" wrap style={{ marginBottom: 12 }}>
        <Select
          aria-label="Person"
          placeholder="Anyone"
          allowClear
          showSearch={{ optionFilterProp: 'label' }}
          style={{ width: 220 }}
          loading={optionsQuery.isLoading}
          value={filter.userId}
          onChange={(userId?: string) => changeFilter({ userId })}
          options={options?.people.map((person) => ({
            value: person.id,
            label: personName(person),
          }))}
        />
        <Select
          aria-label="Area"
          placeholder="Any area"
          allowClear
          style={{ width: 200 }}
          loading={optionsQuery.isLoading}
          value={filter.area}
          onChange={(area?: ElevationArea) => changeFilter({ area })}
          options={options?.areas.map(({ code, name }) => ({
            value: code,
            label: name,
          }))}
        />
        <RangePicker
          placeholder={['Started from', 'Started to']}
          presets={RANGE_PRESETS}
          value={filter.days ?? null}
          onChange={(days) =>
            changeFilter({
              days: days?.[0] && days[1] ? [days[0], days[1]] : undefined,
            })
          }
        />
      </Flex>
      {!options && loadFailed(optionsQuery) && (
        <LoadFailedAlert
          query={optionsQuery}
          title="Failed to load the people and areas to filter by."
        />
      )}
      {failed && (
        <LoadFailedAlert
          query={historyQuery}
          title={
            history
              ? 'The history could not be refreshed, so what is shown may be out of date.'
              : 'Failed to load the history.'
          }
        />
      )}
      {(history || !failed) && (
        <WaydGrid
          columns={pastElevationColumns(canViewUsers)}
          data={history?.items}
          onRefresh={refresh}
          isLoading={!history && isFetching}
          // These would act only on the page shown; the filters above ask the server.
          includeGlobalSearch={false}
          includeColumnFilters={false}
          includeExportButton={false}
          includeIdColumn={false}
          persistStateKey="settings-admin-access-history"
          emptyMessage={
            isFiltered
              ? 'No past admin access matches the filters.'
              : 'No admin access has ended yet.'
          }
          rightSlot={
            <WaydGridPager
              paging={paging}
              totalCount={lastHistory?.totalCount}
              noun="entries"
            />
          }
        />
      )}
    </>
  )
}

export default ElevationHistory
