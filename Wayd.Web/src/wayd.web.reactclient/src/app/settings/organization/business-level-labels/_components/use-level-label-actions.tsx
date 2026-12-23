'use client'

import ConfirmForm from '@/src/components/common/forms/confirm-form'
import useAuth from '@/src/components/contexts/auth'
import { BusinessOrganizationLevelLabelDto } from '@/src/services/api/wayd.schemas'
import {
  useDeleteBusinessOrganizationLevelLabelMutation,
  useSetBusinessOrganizationLevelLabelActiveMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import type { ItemType } from 'antd/es/menu/interface'
import { ReactNode, useState } from 'react'
import LevelLabelForm from './level-label-form'

type DialogId = 'edit' | 'deactivate' | 'activate' | 'delete'

export interface LevelLabelActions {
  /** The menu items for one label; empty when the viewer can change none. */
  getActionItems: (label: BusinessOrganizationLevelLabelDto) => ItemType[]
  /** The open dialog, if any. Render once, beside the list. */
  dialogs: ReactNode
}

/**
 * The actions on a level label, and the dialogs they open. Delete is offered
 * only while no organization has the label; one in use is deactivated instead.
 */
export const useLevelLabelActions = (): LevelLabelActions => {
  const [active, setActive] = useState<{
    dialog: DialogId
    target: BusinessOrganizationLevelLabelDto
  } | null>(null)
  const { hasPermissionClaim } = useAuth()
  const canManage = hasPermissionClaim(
    'Permissions.BusinessOrganizations.Manage',
  )

  const [setLabelActive] = useSetBusinessOrganizationLevelLabelActiveMutation()
  const [deleteLabel] = useDeleteBusinessOrganizationLevelLabelMutation()

  const open = (dialog: DialogId, target: BusinessOrganizationLevelLabelDto) =>
    setActive({ dialog, target })
  const close = () => setActive(null)

  const getActionItems = (
    label: BusinessOrganizationLevelLabelDto,
  ): ItemType[] => {
    if (!canManage) return []

    return [
      { key: 'edit', label: 'Edit', onClick: () => open('edit', label) },
      { key: 'state-divider', type: 'divider' },
      label.isActive
        ? {
            key: 'deactivate',
            label: 'Deactivate',
            onClick: () => open('deactivate', label),
          }
        : {
            key: 'activate',
            label: 'Activate',
            onClick: () => open('activate', label),
          },
      ...(label.organizationCount === 0
        ? [
            {
              key: 'delete',
              label: 'Delete',
              danger: true,
              onClick: () => open('delete', label),
            },
          ]
        : []),
    ]
  }

  const dialogs = !active ? null : (
    <>
      {active.dialog === 'edit' && (
        <LevelLabelForm
          label={active.target}
          onFormComplete={close}
          onFormCancel={close}
        />
      )}
      {(active.dialog === 'deactivate' || active.dialog === 'activate') && (
        <ConfirmForm
          title={`${active.dialog === 'activate' ? 'Activate' : 'Deactivate'} ${active.target.name}?`}
          okText={active.dialog === 'activate' ? 'Activate' : 'Deactivate'}
          onConfirm={() =>
            setLabelActive({
              id: active.target.id,
              isActive: active.dialog === 'activate',
            }).unwrap()
          }
          successMessage={`Label ${active.dialog === 'activate' ? 'activated' : 'deactivated'}.`}
          failureMessage="The label could not be changed."
          onFormComplete={close}
          onFormCancel={close}
        >
          {active.dialog === 'activate'
            ? 'It is offered again when an organization is created or edited.'
            : 'It stops being offered. The organizations that have it keep it.'}
        </ConfirmForm>
      )}
      {active.dialog === 'delete' && (
        <ConfirmForm
          title={`Delete ${active.target.name}?`}
          okText="Delete"
          danger
          onConfirm={() => deleteLabel(active.target.id).unwrap()}
          successMessage="Label deleted."
          failureMessage="The label could not be deleted."
          onFormComplete={close}
          onFormCancel={close}
        >
          No organization has this label, so it can be deleted.
        </ConfirmForm>
      )}
    </>
  )

  return { getActionItems, dialogs }
}

export default useLevelLabelActions
