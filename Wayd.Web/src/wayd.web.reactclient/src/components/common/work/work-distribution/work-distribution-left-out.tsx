'use client'

import { Alert } from 'antd'
import { FC } from 'react'
import { WorkDistributionLeftOutDto } from '@/src/services/api/wayd.schemas'
import WaydTooltip from '../../wayd-tooltip'
import { plural, shortList } from './work-distribution-formatting'

export interface WorkDistributionLeftOutProps {
  leftOut?: WorkDistributionLeftOutDto | null
}

/** Says how much work current relationships leave out, so it does not go missing unseen. */
const WorkDistributionLeftOut: FC<WorkDistributionLeftOutProps> = ({
  leftOut,
}) => {
  if (!leftOut) return null

  const { items, teams } = leftOut
  const names = teams.map((t) => t.name)
  return (
    <Alert
      type="info"
      showIcon
      title={`${plural(items, 'completed item')} not included.`}
      description={
        <>
          Done by{' '}
          <WaydTooltip title={names.join(', ')}>
            <span>{shortList(names)}</span>
          </WaydTooltip>{' '}
          while part of this team of teams, which{' '}
          {teams.length === 1 ? 'it has' : 'they have'} since left. Choose
          Historical to include {items === 1 ? 'it' : 'them'}.
        </>
      }
    />
  )
}

export default WorkDistributionLeftOut
