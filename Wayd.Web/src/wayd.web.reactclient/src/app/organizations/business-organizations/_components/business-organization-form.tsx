'use client'

import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { MarkdownEditor } from '@/src/components/common/markdown'
import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import { BusinessOrganizationDetailsDto } from '@/src/services/api/wayd.schemas'
import {
  useCreateBusinessOrganizationMutation,
  useGetBusinessOrganizationLevelLabelsQuery,
  useUpdateBusinessOrganizationMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import {
  compareCalendarDates,
  parseCalendarDate,
  toCalendarDate,
  todayCalendarDate,
  withCurrentOptions,
} from '@/src/utils'
import { DatePicker, Form, Input, Modal, Select } from 'antd'
import type { Dayjs } from 'dayjs'
import BusinessOrganizationTreeSelect from './business-organization-tree-select'

const { Item } = Form

export interface BusinessOrganizationFormProps {
  /** The organization to edit, or none to create one. */
  organization?: BusinessOrganizationDetailsDto
  /**
   * The parent offered for a new organization, which then starts no earlier
   * than the parent does.
   */
  parent?: Pick<BusinessOrganizationDetailsDto, 'id' | 'startsOn'>
  onFormComplete: () => void
  onFormCancel: () => void
}

interface BusinessOrganizationFormValues {
  name: string
  code: string
  description?: string
  levelLabelId?: string
  parentId: string
  startsOn: Dayjs
}

/**
 * Creates a business organization, or edits one's descriptive fields. Where it
 * sits is asked only on creation; afterwards that changes by moving it.
 */
const BusinessOrganizationForm = ({
  organization,
  parent,
  onFormComplete,
  onFormCancel,
}: BusinessOrganizationFormProps) => {
  const messageApi = useMessage()
  const isEdit = organization !== undefined

  const [createOrganization] = useCreateBusinessOrganizationMutation()
  const [updateOrganization] = useUpdateBusinessOrganizationMutation()
  const labelsQuery = useGetBusinessOrganizationLevelLabelsQuery({
    includeInactive: false,
  })
  const labels = labelsQuery.data

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<BusinessOrganizationFormValues>({
      onSubmit: async (values) => {
        const details = {
          name: values.name.trim(),
          code: values.code,
          description: values.description?.trim() || undefined,
          levelLabelId: values.levelLabelId,
        }
        if (organization) {
          await updateOrganization({
            id: organization.id,
            request: details,
          }).unwrap()
          messageApi.success(`${details.name} updated.`)
        } else {
          await createOrganization({
            ...details,
            parentId: values.parentId,
            startsOn: toCalendarDate(values.startsOn),
          }).unwrap()
          messageApi.success(`${details.name} created.`)
        }
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: `An error occurred while ${isEdit ? 'updating' : 'creating'} the business organization. Please try again.`,
      permission: 'Permissions.BusinessOrganizations.Manage',
    })

  const today = todayCalendarDate()
  const firstDay =
    parent?.startsOn && compareCalendarDates(parent.startsOn, today) > 0
      ? parent.startsOn
      : today

  const startsOn = Form.useWatch('startsOn', form)

  const labelOptions = withCurrentOptions(
    (labels ?? []).map((label) => ({ value: label.id, label: label.name })),
    [
      organization?.levelLabelId && organization.levelLabel
        ? { id: organization.levelLabelId, name: organization.levelLabel }
        : undefined,
    ],
  )

  return (
    <Modal
      title={
        isEdit ? 'Edit Business Organization' : 'Create Business Organization'
      }
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={isEdit ? 'Save' : 'Create'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="business-organization-form"
        initialValues={
          organization
            ? {
                name: organization.name,
                code: organization.code,
                description: organization.description ?? undefined,
                levelLabelId: organization.levelLabelId ?? undefined,
              }
            : { parentId: parent?.id, startsOn: parseCalendarDate(firstDay) }
        }
      >
        <Item
          label="Name"
          name="name"
          rules={[
            { required: true, whitespace: true, message: 'Name is required' },
            { max: 128 },
          ]}
        >
          <Input showCount maxLength={128} />
        </Item>
        <Item
          label="Code"
          name="code"
          rules={[
            { required: true, message: 'Code is required' },
            {
              pattern: /^[A-Z0-9]{2,10}$/,
              message: 'Use 2 to 10 letters and numbers.',
            },
          ]}
          normalize={(value?: string) => (value ?? '').toUpperCase()}
        >
          <Input showCount maxLength={10} />
        </Item>
        {!isEdit && (
          <>
            <Item
              label="Start Date"
              name="startsOn"
              extra="The first day it is in the tree, past or future."
              rules={[{ required: true, message: 'Choose a start date.' }]}
            >
              <DatePicker />
            </Item>
            <Item
              label="Parent"
              name="parentId"
              extra="The organizations in the tree on the start date."
              rules={[{ required: true, message: 'Choose a parent.' }]}
            >
              <BusinessOrganizationTreeSelect
                // The watched date is absent on the first render. Today's tree in
                // its place would clear a parent that is still planned.
                asAt={startsOn ? toCalendarDate(startsOn) : firstDay}
              />
            </Item>
          </>
        )}
        <Item
          label="Level Label"
          name="levelLabelId"
          extra="What your company calls this kind of organization, such as Division."
        >
          {!labels && loadFailed(labelsQuery) ? (
            <LoadFailedAlert
              query={labelsQuery}
              title="The level labels could not be loaded."
            />
          ) : (
            <Select
              allowClear
              loading={labelsQuery.isLoading}
              options={labelOptions}
              placeholder="None"
            />
          )}
        </Item>
        <Item label="Description" name="description" rules={[{ max: 1024 }]}>
          <MarkdownEditor maxLength={1024} />
        </Item>
      </Form>
    </Modal>
  )
}

export default BusinessOrganizationForm
