'use client'

import { Checkbox, Modal } from 'antd'
import { useState } from 'react'
import { useMessage } from '@/src/components/contexts/messaging'
import {
  SubmitStepError,
  useConfirmModal,
  useFeatureFlag,
  useToday,
} from '@/src/hooks'
import {
  CalendarDate,
  formatCalendarDate,
  todayCalendarDate,
} from '@/src/utils/calendar-date'
import {
  TeamMemberDto,
  useRemoveTeamMemberMutation,
  useRemoveTeamOfTeamsMemberMutation,
} from '@/src/store/features/organization/team-members-api'
import {
  useChangeEmployeeAllocationsMutation,
  useGetEmployeeAllocationsQuery,
} from '@/src/store/features/organization/employee-allocations-api'

interface Props {
  teamId: string
  teamType: 'Team' | 'TeamOfTeams'
  member: TeamMemberDto
  onFormComplete: () => void
  onFormCancel: () => void
}

const endedMessage = (from: CalendarDate) =>
  `Their allocation to this team was ended from ${formatCalendarDate(from)}.`

const RemoveTeamMemberForm = ({
  teamId,
  teamType,
  member,
  onFormComplete,
  onFormCancel,
}: Props) => {
  const messageApi = useMessage()
  const [removeTeamMember] = useRemoveTeamMemberMutation()
  const [removeTeamOfTeamsMember] = useRemoveTeamOfTeamsMemberMutation()
  const removeMember =
    teamType === 'Team' ? removeTeamMember : removeTeamOfTeamsMember

  // Membership and allocation are separate, so removing a member leaves their
  // time on the team in place unless it is ended here too.
  const { isEnabled: capacityEnabled } = useFeatureFlag(
    'team-capacity-management',
  )
  const { data: allocations } = useGetEmployeeAllocationsQuery(
    { employeeId: member.employee.id },
    { skip: !capacityEnabled },
  )
  const [changeAllocations] = useChangeEmployeeAllocationsMutation()
  const [endAllocation, setEndAllocation] = useState(true)
  // The day the allocation was ended from, set once it has ended, so a retry
  // after a failed removal only retries the removal.
  const [endedFrom, setEndedFrom] = useState<CalendarDate>()

  const openAllocationsOn = (day: CalendarDate) =>
    (allocations ?? []).filter(
      (a) => a.team.id === teamId && a.canManage && (!a.end || a.end >= day),
    )
  const canEndAllocation =
    openAllocationsOn(useToday()).length > 0 && capacityEnabled

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      // Read here, as the day on screen can lag midnight by a minute.
      const today = todayCalendarDate()
      const openAllocations = openAllocationsOn(today)
      let ended = endedFrom

      // Before the removal: changing a team's allocations needs membership of
      // it, which someone removing themselves no longer has afterwards.
      if (
        capacityEnabled &&
        openAllocations.length > 0 &&
        endAllocation &&
        !ended
      ) {
        const roleIds = [...new Set(openAllocations.map((a) => a.role?.id))]
        const change = await changeAllocations({
          employeeId: member.employee.id,
          request: {
            changes: roleIds.map((roleId) => ({
              teamId,
              roleId,
              start: today,
              percent: 0,
            })),
          },
        })
        if (change.error) {
          throw new SubmitStepError(
            change.error,
            'Could not end the allocation, so the member was not removed.',
          )
        }
        ended = today
        setEndedFrom(today)
      }

      const response = await removeMember({
        teamId,
        employeeId: member.employee.id,
      })
      if (response.error) {
        throw new SubmitStepError(
          response.error,
          'Failed to remove team member.',
          ended && endedMessage(ended),
        )
      }
      messageApi.success(`${member.employee.name} removed from team.`)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'Failed to remove team member.',
    permission: 'Permissions.Teams.Update',
  })

  return (
    <Modal
      title="Remove Team Member"
      open={isOpen}
      onOk={handleOk}
      okText="Remove"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <p>
        Remove <strong>{member.employee.name}</strong> from this team?
      </p>
      {endedFrom ? (
        <p>{endedMessage(endedFrom)}</p>
      ) : (
        canEndAllocation && (
          <Checkbox
            checked={endAllocation}
            onChange={(e) => setEndAllocation(e.target.checked)}
          >
            Also end their allocation to this team from today
          </Checkbox>
        )
      )}
    </Modal>
  )
}

export default RemoveTeamMemberForm
