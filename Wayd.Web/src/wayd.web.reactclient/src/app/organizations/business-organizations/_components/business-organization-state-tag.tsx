import { BusinessOrganizationState } from '@/src/services/api/wayd.schemas'
import { Tag } from 'antd'

export interface BusinessOrganizationStateTagProps {
  state: BusinessOrganizationState
}

/** Marks an organization that is not in the tree today; nothing for an active one. */
const BusinessOrganizationStateTag = ({
  state,
}: BusinessOrganizationStateTagProps) => {
  if (state === 'Active') return null
  return (
    <Tag color={state === 'Planned' ? 'processing' : 'warning'}>{state}</Tag>
  )
}

export default BusinessOrganizationStateTag
