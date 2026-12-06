'use client'

import { Modal } from 'antd'
import { useMessage } from '@/src/components/contexts/messaging'
import useAuth from '@/src/components/contexts/auth'
import { useConfirmModal } from '@/src/hooks'
import { UserSessionResponse } from '@/src/services/api/wayd.schemas'
import { useRevokeSessionMutation } from '@/src/store/features/user-management/user-sessions-api'
import { clientHost } from './client-host'

export interface RevokeSessionFormProps {
  session: UserSessionResponse
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * Confirms ending one of the caller's sessions: signing out this device,
 * signing out another, or disconnecting a connected application.
 */
const RevokeSessionForm = ({
  session,
  onFormComplete,
  onFormCancel,
}: RevokeSessionFormProps) => {
  const messageApi = useMessage()
  const { logout } = useAuth()
  const [revokeSession] = useRevokeSessionMutation()

  const prompt = session.isCurrent
    ? {
        title: 'Sign out of this device?',
        content:
          'This is the session you are using now. You will be returned to the sign-in page.',
        okText: 'Sign out',
        errorMessage: 'Unable to sign out. Please try again.',
      }
    : session.clientId
      ? {
          title: 'Disconnect this application?',
          content: `${session.deviceLabel ?? 'This application'} (${clientHost(session.clientId)}) will lose access to Wayd straight away. To use it again, connect it again.`,
          okText: 'Disconnect',
          errorMessage:
            'Unable to disconnect that application. Please try again.',
        }
      : {
          title: 'Sign out this session?',
          content: `${session.deviceLabel ?? 'This session'} will no longer be able to stay signed in. It may keep working for up to an hour until its current access token expires.`,
          okText: 'Sign out',
          errorMessage: 'Unable to sign out that session. Please try again.',
        }

  // No permission: the endpoint needs only a session, and acts on the caller's own sessions.
  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      // Revoking your own row signs you out of the page you are standing on,
      // so it goes through logout() rather than the revoke call.
      if (session.isCurrent) {
        await logout()
        return true
      }
      await revokeSession(session.id).unwrap()
      messageApi.success(
        session.clientId ? 'Application disconnected.' : 'Session signed out.',
      )
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: prompt.errorMessage,
  })

  return (
    <Modal
      title={prompt.title}
      open={isOpen}
      onOk={handleOk}
      okText={prompt.okText}
      okButtonProps={{ danger: true }}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      {prompt.content}
    </Modal>
  )
}

export default RevokeSessionForm
