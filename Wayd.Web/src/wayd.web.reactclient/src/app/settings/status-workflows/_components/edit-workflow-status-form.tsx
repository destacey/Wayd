'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import {
  StatusCategory,
  StatusCategoryLabelDto,
  WorkflowAliasDto,
  WorkflowStatusDto,
} from '@/src/services/api/wayd.schemas'
import {
  useDescribeWorkflowStatusMutation,
  useReclassifyWorkflowStatusMutation,
  useRenameWorkflowStatusMutation,
} from '@/src/store/features/common/status-workflows-api'
import { Form, Input, Modal, Select, Typography } from 'antd'
import { useState } from 'react'
import { SubmitStepError, useModalForm } from '@/src/hooks'
import {
  statusCategoryFromId,
  statusCategoryOptions,
} from '@/src/components/common/status-workflows'
import {
  aliasFitsCategory,
  buildAliasOptions,
  NO_ALIAS,
} from './workflow-status-alias-options'

const { Item } = Form
const { TextArea } = Input
const { Text } = Typography

const scopeHintId = 'edit-workflow-status-scope'

/**
 * What the dialog may change: everything on a draft; the name and description
 * on a published owned workflow, whose categories and meanings are fixed; only
 * the description on a managed workflow, whose source owns the rest.
 */
export type WorkflowStatusEditScope =
  'all' | 'nameAndDescription' | 'description'

export interface EditWorkflowStatusFormProps {
  workflowId: string
  status: WorkflowStatusDto
  statuses: WorkflowStatusDto[]
  aliases: WorkflowAliasDto[]
  /** What the workflow's owner type calls each category. */
  categoryLabels?: StatusCategoryLabelDto[]
  /** The fields outside the scope are shown read-only. */
  scope?: WorkflowStatusEditScope
  onFormComplete: () => void
  onFormCancel: () => void
}

interface EditWorkflowStatusFormValues {
  name: string
  description?: string | null
  category: StatusCategory
  alias: number
}

/**
 * One dialog over the status endpoints: renaming and reclassifying are separate
 * on the API, so only the halves that changed, and are in scope, are sent. A
 * description-only edit goes through its own endpoint, the one a managed
 * workflow accepts.
 */
const EditWorkflowStatusForm = ({
  workflowId,
  status,
  statuses,
  aliases,
  categoryLabels,
  scope = 'all',
  onFormComplete,
  onFormCancel,
}: EditWorkflowStatusFormProps) => {
  const messageApi = useMessage()

  const [renameWorkflowStatus] = useRenameWorkflowStatusMutation()
  const [reclassifyWorkflowStatus] = useReclassifyWorkflowStatusMutation()
  const [describeWorkflowStatus] = useDescribeWorkflowStatusMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<EditWorkflowStatusFormValues>({
      onSubmit: async (values: EditWorkflowStatusFormValues) => {
        if (scope === 'description') {
          if ((values.description ?? '') !== (status.description ?? '')) {
            await describeWorkflowStatus({
              workflowId,
              statusId: status.id,
              request: { description: values.description },
            }).unwrap()
          }

          messageApi.success('Status updated successfully.')
          return true
        }

        const alias = values.alias ?? NO_ALIAS

        // Compared with the status as last loaded, so after a failed
        // reclassify the refetched status shows the rename saved and OK
        // retries only the reclassify.
        const renamed =
          values.name !== status.name ||
          (values.description ?? '') !== (status.description ?? '')
        const reclassified =
          scope === 'all' &&
          (values.category !== statusCategoryFromId(status.category?.id) ||
            alias !== status.alias)

        if (renamed) {
          await renameWorkflowStatus({
            workflowId,
            statusId: status.id,
            request: {
              name: values.name,
              description: values.description,
            },
          }).unwrap()
        }

        if (reclassified) {
          try {
            await reclassifyWorkflowStatus({
              workflowId,
              statusId: status.id,
              request: { category: values.category, alias },
            }).unwrap()
          } catch (error) {
            throw new SubmitStepError(
              error,
              'An error occurred while changing the category or meaning. Please try again.',
              renamed ? 'The name and description were saved.' : undefined,
            )
          }
        }

        messageApi.success('Status updated successfully.')
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        'An error occurred while updating the status. Please try again.',
      permission: 'Permissions.StatusWorkflows.Update',
    })

  // The watch reports nothing until the form inside the modal has mounted and
  // been filled, so the saved values stand in until then.
  const category =
    (Form.useWatch('category', form) as StatusCategory | undefined) ??
    statusCategoryFromId(status.category?.id)
  const alias =
    (Form.useWatch('alias', form) as number | undefined) ?? status.alias
  const aliasOptions = buildAliasOptions(
    aliases,
    statuses,
    category,
    status.id,
    categoryLabels,
  )
  // Not flagged when the meaning cannot be changed here.
  const canReclassify = scope === 'all'
  const isMisfiled =
    canReclassify && !aliasFitsCategory(aliases, alias, category)
  const isUnknown =
    isMisfiled && !(aliases ?? []).some((a) => a.value === alias)

  // A meaning belongs to one category, so changing the category drops a
  // meaning that does not belong to the new one, and moving to a category the
  // status's saved meaning belongs to brings that meaning back.
  const handleValuesChange = (
    changed: Partial<EditWorkflowStatusFormValues>,
  ) => {
    if (!changed.category) return

    const current = form.getFieldValue('alias') as number | undefined
    if (!aliasFitsCategory(aliases, current, changed.category)) {
      form.setFieldValue('alias', NO_ALIAS)
    }

    const saved = status.alias ?? NO_ALIAS
    if (
      form.getFieldValue('alias') === NO_ALIAS &&
      saved !== NO_ALIAS &&
      aliasFitsCategory(aliases, saved, changed.category)
    ) {
      form.setFieldValue('alias', saved)
    }
  }

  // Seeded once: a partly saved edit refetches the status, and seeding again
  // would replace the category and meaning the user is still trying to save.
  const [initialValues] = useState<Partial<EditWorkflowStatusFormValues>>(
    () => ({
      name: status.name,
      description: status.description,
      category: statusCategoryFromId(status.category?.id),
      alias: status.alias ?? NO_ALIAS,
    }),
  )

  return (
    <Modal
      title="Edit Status"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Save"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form
        form={form}
        size="small"
        layout="vertical"
        onValuesChange={handleValuesChange}
        name="edit-workflow-status-form"
        initialValues={initialValues}
      >
        {scope !== 'all' && (
          <Item>
            <Text type="secondary" id={scopeHintId}>
              {scope === 'description'
                ? 'This workflow is kept by a sync. Only the description can be changed here.'
                : 'This workflow is published, so its categories and meanings are fixed. Clone it to change them.'}
            </Text>
          </Item>
        )}
        <Item
          label="Name"
          name="name"
          rules={[{ required: true, message: 'Name is required' }, { max: 64 }]}
        >
          <Input
            showCount
            maxLength={64}
            disabled={scope === 'description'}
            aria-describedby={
              scope === 'nameAndDescription' ? scopeHintId : undefined
            }
          />
        </Item>
        <Item
          label="Category"
          name="category"
          tooltip="The high-level bucket the status belongs to. Reports and metrics read the category rather than the status name."
          rules={[{ required: true, message: 'Category is required' }]}
        >
          <Select
            placeholder="Select a category"
            options={statusCategoryOptions(categoryLabels)}
            disabled={!canReclassify}
          />
        </Item>
        <Item
          label="Meaning"
          name="alias"
          tooltip="The well-known meaning this status carries for its owner type. Each meaning belongs to one category, and only one status can hold it, so only the chosen category's untaken meanings are listed."
          validateStatus={isMisfiled ? 'warning' : undefined}
          help={
            isMisfiled
              ? isUnknown
                ? 'This meaning no longer exists. Choose None or another meaning.'
                : 'This meaning belongs under another category. Move the status there, or choose another meaning.'
              : undefined
          }
        >
          <Select options={aliasOptions} disabled={!canReclassify} />
        </Item>
        <Item name="description" label="Description" rules={[{ max: 512 }]}>
          <TextArea
            autoSize={{ minRows: 3, maxRows: 6 }}
            showCount
            maxLength={512}
            aria-describedby={scope !== 'all' ? scopeHintId : undefined}
          />
        </Item>
      </Form>
    </Modal>
  )
}

export default EditWorkflowStatusForm
