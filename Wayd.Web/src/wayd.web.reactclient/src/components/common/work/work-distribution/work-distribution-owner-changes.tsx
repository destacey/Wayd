'use client'

import { Alert } from 'antd'
import { FC } from 'react'
import {
  TeamRelationships,
  WorkDistributionOwnerChangeDto,
} from '@/src/services/api/wayd.schemas'
import { formatCalendarDate } from '@/src/utils/calendar-date'
import WaydTooltip from '../../wayd-tooltip'
import { organizationLabel, shortList } from './work-distribution-formatting'

export interface WorkDistributionOwnerChangesProps {
  changes: WorkDistributionOwnerChangeDto[]
  relationships: TeamRelationships
}

/** Says that the range spans a change of owner, and which owner the figures use. */
const WorkDistributionOwnerChanges: FC<WorkDistributionOwnerChangesProps> = ({
  changes,
  relationships,
}) => {
  if (changes.length === 0) return null

  return (
    <Alert
      type="info"
      showIcon
      title="Ownership changed in this date range."
      description={
        <>
          <ul style={{ margin: 0, paddingInlineStart: 20 }}>
            {changes.map(({ date, from, to, teams }) => {
              const names = teams.map((t) => t.name)
              return (
                <li key={`${date}-${from.id}-${to.id}`}>
                  {formatCalendarDate(date)}:{' '}
                  <WaydTooltip title={names.join(', ')}>
                    <span>{shortList(names)}</span>
                  </WaydTooltip>
                  {` went from ${organizationLabel(from)} to ${organizationLabel(to)}`}
                </li>
              )
            })}
          </ul>
          {relationships === TeamRelationships.Current
            ? "All work is under its team's current owner."
            : 'Work is under the owner its team had on the day it was done.'}
        </>
      }
    />
  )
}

export default WorkDistributionOwnerChanges
