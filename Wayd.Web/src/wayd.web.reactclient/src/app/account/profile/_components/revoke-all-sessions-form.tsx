'use client'

import { Modal } from 'antd'
import useAuth from '@/src/components/contexts/auth'
import { useConfirmModal } from '@/src/hooks'
import { useRevokeAllSessionsMutation } from '@/src/store/features/user-management/user-sessions-api'

export interface RevokeAllSessionsFormProps {
  onFormComplete: () => void
  onFormCancel: () => void
}

/** Confirms signing the caller out of every device, this one included. */
const RevokeAllSessionsForm = ({
  onFormComplete,
  onFormCancel,
}: RevokeAllSessionsFormProps) => {
  const { logout } = useAuth()
  const [revokeAllSessions] = useRevokeAllSessionsMutation()

  // No permission: the endpoint needs only a session, and acts on the caller's own sessions.
  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await revokeAllSessions().unwrap()
      // The call revoked this session too, so finish locally rather than leaving the
      // user in a UI whose credentials the server has already discarded.
      await logout()
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'Unable to sign out all devices. Please try again.',
  })

  return (
    <Modal
      title="Sign out of all devices?"
      open={isOpen}
      onOk={handleOk}
      okText="Sign out everywhere"
      okButtonProps={{ danger: true }}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      Every session, including this one, will be signed out. You will be
      returned to the sign-in page; other devices may keep working for up to an
      hour until their access tokens expire.
    </Modal>
  )
}

export default RevokeAllSessionsForm
