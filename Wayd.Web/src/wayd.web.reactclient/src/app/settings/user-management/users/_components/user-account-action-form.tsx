'use client'

import { Modal } from 'antd'
import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import {
  useActivateUserMutation,
  useCancelProviderMigrationMutation,
  useCancelTenantMigrationMutation,
  useDeactivateUserMutation,
  useUnlockUserMutation,
} from '@/src/store/features/user-management/users-api'

/** A one-step change to a user's account, confirmed before it is made. */
export type UserAccountAction =
  | 'unlock'
  | 'activate'
  | 'deactivate'
  | 'cancel-tenant-migration'
  | 'cancel-provider-migration'

export interface UserAccountActionFormProps {
  action: UserAccountAction
  userId: string
  /** The user's full name, for the question the dialog asks. */
  userName: string
  onFormComplete: () => void
  onFormCancel: () => void
}

interface ActionText {
  title: string
  question: (name: string) => string
  okText: string
  cancelText?: string
  danger: boolean
  success: string
  failure: string
}

const actionText: Record<UserAccountAction, ActionText> = {
  unlock: {
    title: 'Unlock Account',
    question: (name) => `Are you sure you want to unlock ${name}?`,
    okText: 'Unlock',
    danger: false,
    success: 'Account unlocked successfully.',
    failure: 'Failed to unlock the account.',
  },
  activate: {
    title: 'Activate Account',
    question: (name) => `Are you sure you want to activate ${name}?`,
    okText: 'Activate',
    danger: false,
    success: 'Account activated successfully.',
    failure: 'Failed to activate the account.',
  },
  deactivate: {
    title: 'Deactivate Account',
    question: (name) => `Are you sure you want to deactivate ${name}?`,
    okText: 'Deactivate',
    danger: true,
    success: 'Account deactivated successfully.',
    failure: 'Failed to deactivate the account.',
  },
  'cancel-tenant-migration': {
    title: 'Cancel Pending Migration',
    question: (name) => `Cancel the pending tenant migration for ${name}?`,
    okText: 'Cancel Migration',
    cancelText: 'Keep Pending',
    danger: true,
    success: 'Pending migration canceled.',
    failure: 'Failed to cancel the pending migration.',
  },
  'cancel-provider-migration': {
    title: 'Cancel Pending Provider Migration',
    question: (name) => `Cancel the pending provider migration for ${name}?`,
    okText: 'Cancel Migration',
    cancelText: 'Keep Pending',
    danger: true,
    success: 'Pending provider migration canceled.',
    failure: 'Failed to cancel the pending provider migration.',
  },
}

const UserAccountActionForm = ({
  action,
  userId,
  userName,
  onFormComplete,
  onFormCancel,
}: UserAccountActionFormProps) => {
  const messageApi = useMessage()
  const [unlockUser] = useUnlockUserMutation()
  const [activateUser] = useActivateUserMutation()
  const [deactivateUser] = useDeactivateUserMutation()
  const [cancelTenantMigration] = useCancelTenantMigrationMutation()
  const [cancelProviderMigration] = useCancelProviderMigrationMutation()

  const text = actionText[action]
  const run = {
    unlock: unlockUser,
    activate: activateUser,
    deactivate: deactivateUser,
    'cancel-tenant-migration': cancelTenantMigration,
    'cancel-provider-migration': cancelProviderMigration,
  }[action]

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await run(userId).unwrap()
      messageApi.success(text.success)
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: text.failure,
    // Every one of these endpoints requires Users.Update.
    permission: 'Permissions.Users.Update',
  })

  return (
    <Modal
      title={text.title}
      open={isOpen}
      onOk={handleOk}
      okText={text.okText}
      okButtonProps={{ danger: text.danger }}
      cancelText={text.cancelText}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      {text.question(userName)}
    </Modal>
  )
}

export default UserAccountActionForm
