'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { InitWorkspaceIntegrationRequest } from '@/src/services/api/wayd.schemas'
import { useInitAzdoConnectionWorkspaceMutation } from '@/src/store/features/app-integration/azdo-integration-api'
import { Alert, Form, Input, Modal } from 'antd'
import { useModalForm } from '@/src/hooks'
import { suggestWorkspaceKey } from './project-defaults'

const { Item } = Form

export interface InitWorkspaceIntegrationFormProps {
  connectionId: string
  externalId: string
  workspaceName: string
  /** The project's process name when Wayd has not set that process up yet. */
  newProcessName?: string
  onFormSave: () => void
  onFormCancel: () => void
}

interface InitWorkspaceIntegrationFormValues {
  workspaceKey: string
  workspaceName: string
}

const mapToRequestValues = (values: InitWorkspaceIntegrationFormValues) => {
  return {
    workspaceKey: values.workspaceKey,
    workspaceName: values.workspaceName,
  } as InitWorkspaceIntegrationRequest
}

const InitWorkspaceIntegrationForm = ({
  connectionId,
  externalId,
  workspaceName,
  newProcessName,
  onFormSave,
  onFormCancel,
}: InitWorkspaceIntegrationFormProps) => {
  const messageApi = useMessage()

  const [initAzdoConnectionWorkspace] = useInitAzdoConnectionWorkspaceMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<InitWorkspaceIntegrationFormValues>({
      onSubmit: async (values: InitWorkspaceIntegrationFormValues) => {
        const request = mapToRequestValues(values)
        request.id = connectionId
        request.externalId = externalId

        await initAzdoConnectionWorkspace(request).unwrap()
        messageApi.success(
          `${workspaceName} is set up. Its work items sync on the next work sync; start one from Sync History.`,
        )
        return true
      },
      onComplete: onFormSave,
      onCancel: onFormCancel,
      errorMessage: `Failed to set up ${workspaceName}.`,
      permission: 'Permissions.Connections.Update',
    })

  return (
    <Modal
      title={`Set Up ${workspaceName}`}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Set Up"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      {newProcessName && (
        <Alert
          type="info"
          showIcon
          style={{ marginBottom: 16 }}
          title={`This also sets up the ${newProcessName} process in Wayd: its work types, statuses and workflows.`}
        />
      )}
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="init-workspace-form"
        initialValues={{
          workspaceName,
          workspaceKey: suggestWorkspaceKey(workspaceName),
        }}
      >
        <Item
          name="workspaceKey"
          label="Workspace Key"
          extra="The workspace key is a unique identifier for the workspace. Workspace key's must be uppercase letters and numbers only, start with an uppercase letter, and be between 2-20 characters."
          rules={[
            {
              required: true,
              message: 'The Workspace Key field is required.',
            },
            {
              min: 2,
              max: 20,
              message:
                'The Workspace Key field must be between 2-20 characters.',
            },
            {
              pattern: /^([A-Z][A-Z0-9]{1,19})$/,
              message:
                "The Workspace Key field is invalid. Workspace key's must be uppercase letters and numbers only and start with an uppercase letter.",
            },
          ]}
        >
          <Input
            showCount
            maxLength={20}
            onInput={(e) =>
              ((e.target as HTMLInputElement).value = (
                e.target as HTMLInputElement
              ).value.toUpperCase())
            }
          />
        </Item>
        <Item
          label="Workspace Name"
          name="workspaceName"
          rules={[{ required: true }]}
        >
          <Input showCount maxLength={64} />
        </Item>
      </Form>
    </Modal>
  )
}

export default InitWorkspaceIntegrationForm
