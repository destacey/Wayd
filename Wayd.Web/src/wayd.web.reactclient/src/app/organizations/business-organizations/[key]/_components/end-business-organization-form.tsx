'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  useCorrectBusinessOrganizationEndMutation,
  useEndBusinessOrganizationMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import {
  type CalendarDate,
  parseCalendarDate,
  toCalendarDate,
} from '@/src/utils'
import { DatePicker, Flex, Form, Modal, Typography } from 'antd'
import type { Dayjs } from 'dayjs'

const { Item } = Form
const { Text } = Typography

export interface EndBusinessOrganizationFormProps {
  /** The organization; with an end already, its last day is corrected. */
  organization: { id: string; name: string; endsOn?: CalendarDate | null }
  onFormComplete: () => void
  onFormCancel: () => void
}

interface EndBusinessOrganizationFormValues {
  lastDay: Dayjs
}

/** Ends an organization on a day, or corrects the last day of one with an end. */
const EndBusinessOrganizationForm = ({
  organization,
  onFormComplete,
  onFormCancel,
}: EndBusinessOrganizationFormProps) => {
  const { id, name, endsOn } = organization
  const messageApi = useMessage()
  const [endOrganization] = useEndBusinessOrganizationMutation()
  const [correctEnd] = useCorrectBusinessOrganizationEndMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<EndBusinessOrganizationFormValues>({
      onSubmit: async (values) => {
        const request = { id, lastDay: toCalendarDate(values.lastDay) }
        if (endsOn) {
          await correctEnd(request).unwrap()
          messageApi.success('Last day corrected.')
        } else {
          await endOrganization(request).unwrap()
          messageApi.success(`Last day set for ${name}.`)
        }
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: endsOn
        ? 'An error occurred while correcting the last day. Please try again.'
        : `An error occurred while ending ${name}. Please try again.`,
      permission: 'Permissions.BusinessOrganizations.Manage',
    })

  return (
    <Modal
      title={endsOn ? 'Correct Last Day' : `End ${name}`}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={endsOn ? 'Correct' : 'End'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap="small">
        <Text type="secondary">
          It leaves the tree after its last day, and its history is kept.
          Anything beneath it must be moved or ended by then.
        </Text>
        <Form
          form={form}
          size="small"
          layout="vertical"
          name="end-business-organization-form"
          initialValues={
            endsOn ? { lastDay: parseCalendarDate(endsOn) } : undefined
          }
        >
          <Item
            label="Last Day"
            name="lastDay"
            extra="The last day it is in the tree, past or future."
            rules={[{ required: true, message: 'Choose the last day.' }]}
          >
            <DatePicker />
          </Item>
        </Form>
      </Flex>
    </Modal>
  )
}

export default EndBusinessOrganizationForm
