'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  useCreateScoringModelVersionMutation,
  useUpdateScoringModelVersionMutation,
} from '@/src/store/features/scoring/scoring-models-api'
import { Form, Input, Modal, Typography } from 'antd'

const { TextArea } = Input
const { Item } = Form
const { Text } = Typography

export type ScoringModelVersionFormProps = {
  onFormComplete: () => void
  onFormCancel: () => void
} & (
  | {
      /** Creates the next version of this model, copied from its current version. */
      mode: 'create'
      scoringModelId: string
      currentVersion: number
    }
  | {
      /** Changes the change note of this draft version. */
      mode: 'edit'
      versionId: string
      version: number
      changeNote?: string | null
    }
)

interface ScoringModelVersionFormValues {
  changeNote?: string
}

/**
 * Creates a new draft version of a scoring model, or changes a draft's change note. Both ask only for the note,
 * so they share one form.
 */
const ScoringModelVersionForm = (props: ScoringModelVersionFormProps) => {
  const { onFormComplete, onFormCancel } = props
  const messageApi = useMessage()

  const [createVersion] = useCreateScoringModelVersionMutation()
  const [updateVersion] = useUpdateScoringModelVersionMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<ScoringModelVersionFormValues>({
      onSubmit: async (values) => {
        const changeNote = values.changeNote?.trim() || null
        if (props.mode === 'create') {
          const response = await createVersion({
            id: props.scoringModelId,
            changeNote,
          })
          if (response.error) throw response.error
          messageApi.success(
            `Version ${props.currentVersion + 1} created as a draft.`,
          )
        } else {
          const response = await updateVersion({
            versionId: props.versionId,
            changeNote,
          })
          if (response.error) throw response.error
          messageApi.success('Change note updated.')
        }
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        props.mode === 'create'
          ? 'An error occurred while creating the version. Please try again.'
          : 'An error occurred while updating the change note. Please try again.',
      permission: 'Permissions.ScoringModels.Update',
    })

  return (
    <Modal
      title={
        props.mode === 'create'
          ? 'New Version'
          : `Edit Version ${props.version} Change Note`
      }
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={props.mode === 'create' ? 'Create' : 'Save'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      {props.mode === 'create' && (
        <Text type="secondary">
          Version {props.currentVersion + 1} starts as an editable draft copied
          from version {props.currentVersion}. Version {props.currentVersion}{' '}
          stays current until you activate the draft.
        </Text>
      )}
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="scoring-model-version-form"
        initialValues={{
          changeNote:
            props.mode === 'edit' ? (props.changeNote ?? undefined) : undefined,
        }}
        style={{ marginTop: 12 }}
      >
        <Item
          label="Change Note"
          name="changeNote"
          extra="What this version changes, such as Added Strategic Fit."
          rules={[{ max: 256 }]}
        >
          <TextArea
            autoSize={{ minRows: 2, maxRows: 4 }}
            showCount
            maxLength={256}
          />
        </Item>
      </Form>
    </Modal>
  )
}

export default ScoringModelVersionForm
