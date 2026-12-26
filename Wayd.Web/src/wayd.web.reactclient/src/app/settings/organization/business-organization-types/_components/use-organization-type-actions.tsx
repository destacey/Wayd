'use client'

import ConfirmForm from '@/src/components/common/forms/confirm-form'
import useAuth from '@/src/components/contexts/auth'
import { BusinessOrganizationTypeDto } from '@/src/services/api/wayd.schemas'
import {
  useDeleteBusinessOrganizationTypeMutation,
  useSetBusinessOrganizationTypeActiveMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import type { ItemType } from 'antd/es/menu/interface'
import { ReactNode, useState } from 'react'
import OrganizationTypeForm from './organization-type-form'

type DialogId = 'edit' | 'deactivate' | 'activate' | 'delete'

export interface OrganizationTypeActions {
  /** The menu items for one type; empty when the viewer can change none. */
  getActionItems: (organizationType: BusinessOrganizationTypeDto) => ItemType[]
  /** The open dialog, if any. Render once, beside the list. */
  dialogs: ReactNode
}

/**
 * The actions on an organization type, and the dialogs they open. Delete is offered
 * only while no organization has the type; one in use is deactivated instead.
 */
export const useOrganizationTypeActions = (): OrganizationTypeActions => {
  const [active, setActive] = useState<{
    dialog: DialogId
    target: BusinessOrganizationTypeDto
  } | null>(null)
  const { hasPermissionClaim } = useAuth()
  const canManage = hasPermissionClaim(
    'Permissions.BusinessOrganizations.Manage',
  )

  const [setTypeActive] = useSetBusinessOrganizationTypeActiveMutation()
  const [deleteType] = useDeleteBusinessOrganizationTypeMutation()

  const open = (dialog: DialogId, target: BusinessOrganizationTypeDto) =>
    setActive({ dialog, target })
  const close = () => setActive(null)

  const getActionItems = (
    organizationType: BusinessOrganizationTypeDto,
  ): ItemType[] => {
    if (!canManage) return []

    return [
      {
        key: 'edit',
        label: 'Edit',
        onClick: () => open('edit', organizationType),
      },
      { key: 'state-divider', type: 'divider' },
      organizationType.isActive
        ? {
            key: 'deactivate',
            label: 'Deactivate',
            onClick: () => open('deactivate', organizationType),
          }
        : {
            key: 'activate',
            label: 'Activate',
            onClick: () => open('activate', organizationType),
          },
      ...(organizationType.organizationCount === 0
        ? [
            {
              key: 'delete',
              label: 'Delete',
              danger: true,
              onClick: () => open('delete', organizationType),
            },
          ]
        : []),
    ]
  }

  const dialogs = !active ? null : (
    <>
      {active.dialog === 'edit' && (
        <OrganizationTypeForm
          organizationType={active.target}
          onFormComplete={close}
          onFormCancel={close}
        />
      )}
      {(active.dialog === 'deactivate' || active.dialog === 'activate') && (
        <ConfirmForm
          title={`${active.dialog === 'activate' ? 'Activate' : 'Deactivate'} ${active.target.name}?`}
          okText={active.dialog === 'activate' ? 'Activate' : 'Deactivate'}
          onConfirm={() =>
            setTypeActive({
              id: active.target.id,
              isActive: active.dialog === 'activate',
            }).unwrap()
          }
          successMessage={`Type ${active.dialog === 'activate' ? 'activated' : 'deactivated'}.`}
          failureMessage="The type could not be changed."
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
          onConfirm={() => deleteType(active.target.id).unwrap()}
          successMessage="Type deleted."
          failureMessage="The type could not be deleted."
          onFormComplete={close}
          onFormCancel={close}
        >
          No organization has this type, so it can be deleted.
        </ConfirmForm>
      )}
    </>
  )

  return { getActionItems, dialogs }
}

export default useOrganizationTypeActions
