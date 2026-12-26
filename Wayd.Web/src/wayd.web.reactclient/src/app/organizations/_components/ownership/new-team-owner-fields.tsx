'use client'

import { BusinessOrganizationTreeSelect } from '@/src/app/organizations/business-organizations/_components'
import useAuth from '@/src/components/contexts/auth'
import { useFeatureFlag } from '@/src/hooks'
import { toCalendarDate } from '@/src/utils'
import { DatePicker, Form } from 'antd'
import type { Dayjs } from 'dayjs'

const { Item } = Form

/**
 * The owner of a team being created, for a form with an `activeDate`. Renders
 * nothing while business organizations are off, or for someone who cannot view
 * them and so cannot choose one.
 */
const NewTeamOwnerFields = () => {
  const { isEnabled } = useFeatureFlag('business-organizations')
  const { hasPermissionClaim } = useAuth()
  const activeDate = Form.useWatch<Dayjs | undefined>('activeDate')
  const ownerStartsOn = Form.useWatch<Dayjs | null | undefined>('ownerStartsOn')
  const firstDay = ownerStartsOn ?? activeDate

  if (
    !isEnabled ||
    !hasPermissionClaim('Permissions.BusinessOrganizations.View')
  )
    return null

  return (
    <>
      <Item
        name="ownerOrganizationId"
        label="Business Organization"
        extra="Optional. The part of the business accountable for the team. Once the team is in a team of teams, it has that one's owner instead."
      >
        <BusinessOrganizationTreeSelect
          asAt={firstDay ? toCalendarDate(firstDay) : undefined}
          asOwner
        />
      </Item>
      <Item
        name="ownerStartsOn"
        label="Owner Start Date"
        extra="The first day it is the owner. Leave blank for the active date. The organizations offered are those in the tree that day."
        dependencies={['ownerOrganizationId']}
        rules={[
          ({ getFieldValue }) => ({
            // Also catches an owner cleared because it is not in the tree that day.
            validator: (_, day?: Dayjs | null) =>
              day && !getFieldValue('ownerOrganizationId')
                ? Promise.reject(
                    new Error(
                      'Choose a business organization, or clear this date.',
                    ),
                  )
                : Promise.resolve(),
          }),
        ]}
      >
        <DatePicker />
      </Item>
    </>
  )
}

export default NewTeamOwnerFields
