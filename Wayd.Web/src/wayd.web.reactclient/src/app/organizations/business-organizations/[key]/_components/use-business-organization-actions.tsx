'use client'

import ConfirmForm from '@/src/components/common/forms/confirm-form'
import useAuth from '@/src/components/contexts/auth'
import { BusinessOrganizationDetailsDto } from '@/src/services/api/wayd.schemas'
import {
  useDeleteBusinessOrganizationMutation,
  useReinstateBusinessOrganizationMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import { formatCalendarDate } from '@/src/utils'
import type { ItemType } from 'antd/es/menu/interface'
import { ReactNode, useState } from 'react'
import { BusinessOrganizationForm } from '../../_components'
import EndBusinessOrganizationForm from './end-business-organization-form'
import PlaceBusinessOrganizationForm from './place-business-organization-form'

type DialogId = 'edit' | 'create' | 'move' | 'end' | 'reinstate' | 'delete'

export interface BusinessOrganizationActions {
  /** The record's menu; empty when the viewer can change nothing. */
  actionItems: ItemType[]
  /** The open dialog, if any. Render once, beside the record. */
  dialogs: ReactNode
}

/**
 * The actions on a business organization, and the dialogs they open. The top of
 * the tree is only edited or added to: it has no parent and no end. Delete is
 * offered while nothing has ever been beneath the organization; any other is
 * ended instead.
 */
export const useBusinessOrganizationActions = (
  organization: BusinessOrganizationDetailsDto | undefined,
  onDeleted: () => void,
): BusinessOrganizationActions => {
  const [dialog, setDialog] = useState<DialogId | null>(null)
  const { hasPermissionClaim } = useAuth()
  const canManage = hasPermissionClaim(
    'Permissions.BusinessOrganizations.Manage',
  )

  const [reinstate] = useReinstateBusinessOrganizationMutation()
  const [deleteOrganization] = useDeleteBusinessOrganizationMutation()

  if (!organization || !canManage) return { actionItems: [], dialogs: null }

  const { id, name, isRoot, state, endsOn, canBeDeleted } = organization
  const close = () => setDialog(null)

  const item = (key: DialogId, label: string, danger = false): ItemType => ({
    key,
    label,
    danger,
    onClick: () => setDialog(key),
  })

  const hasEnded = state === 'Ended'
  const reinstateLabel = hasEnded ? 'Reinstate' : 'Remove Last Day'

  const actionItems: ItemType[] = [
    item('edit', 'Edit'),
    // Nothing can be added beneath one with an end: it would outlast its parent.
    ...(endsOn ? [] : [item('create', 'Add Organization Beneath')]),
    ...(isRoot
      ? []
      : [
          item('move', 'Move'),
          { key: 'end-divider', type: 'divider' as const },
          item('end', endsOn ? 'Correct Last Day' : 'End'),
          ...(endsOn ? [item('reinstate', reinstateLabel)] : []),
          ...(canBeDeleted ? [item('delete', 'Delete', true)] : []),
        ]),
  ]

  const formEvents = { onFormComplete: close, onFormCancel: close }

  const dialogs = (
    <>
      {dialog === 'edit' && (
        <BusinessOrganizationForm organization={organization} {...formEvents} />
      )}
      {dialog === 'create' && (
        <BusinessOrganizationForm parent={organization} {...formEvents} />
      )}
      {dialog === 'move' && (
        <PlaceBusinessOrganizationForm
          organization={organization}
          {...formEvents}
        />
      )}
      {dialog === 'end' && (
        <EndBusinessOrganizationForm
          organization={organization}
          {...formEvents}
        />
      )}
      {dialog === 'reinstate' && (
        <ConfirmForm
          title={
            hasEnded ? `Reinstate ${name}?` : `Remove the last day of ${name}?`
          }
          okText={reinstateLabel}
          onConfirm={() => reinstate(id).unwrap()}
          successMessage={`${name} no longer has an end.`}
          failureMessage="The end could not be removed."
          {...formEvents}
        >
          {`Its last day, ${formatCalendarDate(endsOn)}, is removed, as if it had not been ended. It stays beneath the parent it has on that day. Anything a new owner has taken over stays with that owner.`}
        </ConfirmForm>
      )}
      {dialog === 'delete' && (
        <ConfirmForm
          title={`Delete ${name}?`}
          okText="Delete"
          danger
          onConfirm={() =>
            deleteOrganization({
              id,
              parentIds: [
                ...new Set(organization.parentPeriods.map((p) => p.parent.id)),
              ],
            }).unwrap()
          }
          successMessage={`${name} deleted.`}
          failureMessage={`${name} could not be deleted.`}
          onFormComplete={() => {
            close()
            onDeleted()
          }}
          onFormCancel={close}
        >
          Delete is for an organization created by mistake. If it existed and
          has closed, end it instead, which keeps its history.
        </ConfirmForm>
      )}
    </>
  )

  return { actionItems, dialogs }
}

export default useBusinessOrganizationActions
