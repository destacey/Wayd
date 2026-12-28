'use client'

import { useState } from 'react'
import { Flex, Select } from 'antd'
import {
  WaydGrid,
  enumFilterOptions,
  type ServerPageRequest,
} from '@/src/components/common/wayd-grid'
import { accessElevationsGetHistory } from '@/src/services/api/access-elevations'
import { ElevationArea } from '@/src/services/api/wayd.schemas'
import { useElevationHistoryFilterOptions } from '@/src/store/features/user-management/access-elevations-api'
import { AREA_NAMES } from './recorded-elevation'
import { pastElevationColumns } from './recorded-elevation-columns'

/** The fields `GetElevationHistoryQuery.Fields` filters and sorts by. */
const HISTORY_FIELDS = ['person', 'startedAt'] as const

const AREA_OPTIONS = enumFilterOptions(ElevationArea, AREA_NAMES)

export interface ElevationHistoryProps {
  canViewUsers: boolean
  /** A value that changes whenever who has access on is asked for, so that both lists are read together. */
  refreshKey: unknown
  /** Reloads who has access on, so that nobody whose access just ended is in both lists. */
  onRefresh: () => void
}

/** Everyone's admin access that has ended, as one list the server pages, sorts and filters. */
const ElevationHistory = ({
  canViewUsers,
  refreshKey,
  onRefresh,
}: ElevationHistoryProps) => {
  const [area, setArea] = useState<ElevationArea>()
  const personOptions = useElevationHistoryFilterOptions()('person')

  const fetchPage = async ({
    page,
    pageSize,
    filter,
    sort,
    signal,
  }: ServerPageRequest) => {
    const { items, totalCount } = await accessElevationsGetHistory(
      { area, page, pageSize, filter, sort },
      { signal },
    )
    return { items, totalCount }
  }

  return (
    <>
      <Flex style={{ marginBottom: 12 }}>
        <Select
          aria-label="Area"
          placeholder="Any area"
          allowClear
          style={{ width: 200 }}
          value={area}
          onChange={setArea}
          options={AREA_OPTIONS}
        />
      </Flex>
      <WaydGrid
        columns={pastElevationColumns(canViewUsers, personOptions)}
        server={{
          fetchPage,
          listKey: area,
          fields: HISTORY_FIELDS,
          noun: 'entries',
          nounOne: 'entry',
          refreshKey,
        }}
        onRefresh={onRefresh}
        includeIdColumn={false}
        csvFileName="admin-access-history"
        persistStateKey="settings-admin-access-history"
        emptyMessage={
          area
            ? 'No past admin access matches the filters.'
            : 'No admin access has ended yet.'
        }
        emptyFilteredMessage="No past admin access matches the filters."
      />
    </>
  )
}

export default ElevationHistory
