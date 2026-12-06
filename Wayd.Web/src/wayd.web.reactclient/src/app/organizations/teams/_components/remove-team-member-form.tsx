'use client'

import { Checkbox, Modal } from 'antd'
import { useState } from 'react'
import { useMessage } from '@/src/components/contexts/messaging'
import { SubmitStepError, useConfirmModal, useFeatureFlag } from '@/src/hooks'
import { todayCalendarDate } from '@/src/utils'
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
  // Set once the allocation has ended, so a retry after a failed removal
  // only retries the removal.
  const [allocationEnded, setAllocationEnded] = useState(false)

  const today = todayCalendarDate()
  const openAllocations = (allocations ?? []).filter(
    (a) => a.team.id === teamId && a.canManage && (!a.end || a.end >= today),
  )
  const canEndAllocation = capacityEnabled && openAllocations.length > 0

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      let endedNow = false

      // Before the removal: changing a team's allocations needs membership of
      // it, which someone removing themselves no longer has afterwards.
      if (canEndAllocation && endAllocation && !allocationEnded) {
        const roleIds = [...new Set(openAllocations.map((a) => a.role?.id))]
        const ended = await changeAllocations({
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
        if (ended.error) {
          throw new SubmitStepError(
            ended.error,
            'Could not end the allocation, so the member was not removed.',
          )
        }
        endedNow = true
        setAllocationEnded(true)
      }

      const response = await removeMember({
        teamId,
        employeeId: member.employee.id,
      })
      if (response.error) {
        throw new SubmitStepError(
          response.error,
          'Failed to remove team member.',
          endedNow || allocationEnded
            ? 'Their allocation to this team was ended from today.'
            : undefined,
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
      {allocationEnded ? (
        <p>Their allocation to this team was ended from today.</p>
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
