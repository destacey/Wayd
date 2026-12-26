'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  useCorrectBusinessOrganizationEndMutation,
  useEndBusinessOrganizationMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import {
  addCalendarDays,
  type CalendarDate,
  parseCalendarDate,
  toCalendarDate,
} from '@/src/utils'
import { DatePicker, Flex, Form, Modal, Typography } from 'antd'
import type { Dayjs } from 'dayjs'
import { BusinessOrganizationTreeSelect } from '../../_components'

const { Item } = Form
const { Text } = Typography

export interface EndBusinessOrganizationFormProps {
  /** The organization; with an end already, its last day is corrected. */
  organization: { id: string; name: string; endsOn?: CalendarDate | null }
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * Whether the organization could own something after the day that it does not
 * own now. A last day kept or moved later hands nothing over, and the server
 * ignores a successor named with it.
 */
const canHandOver = (lastDay: CalendarDate, endsOn?: CalendarDate | null) =>
  !endsOn || lastDay < endsOn

interface EndBusinessOrganizationFormValues {
  lastDay: Dayjs
  successorId?: string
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
        const day = toCalendarDate(values.lastDay)
        const request = {
          lastDay: day,
          successorId: canHandOver(day, endsOn)
            ? (values.successorId ?? null)
            : null,
        }
        if (endsOn) {
          await correctEnd({ id, request }).unwrap()
          messageApi.success('Last day corrected.')
        } else {
          await endOrganization({ id, request }).unwrap()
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

  const chosenDay = Form.useWatch('lastDay', form)
  const lastDay = chosenDay ? toCalendarDate(chosenDay) : endsOn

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
          {endsOn &&
            ' What a new owner has already taken over stays with it. To give that another owner, change it on the team itself.'}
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
          {(!lastDay || canHandOver(lastDay, endsOn)) && (
            <Item
              label="New Owner"
              name="successorId"
              extra="Takes over everything it owns, such as teams, from the day after. Needed only when it would own something then, which can include inactive teams and teams that have an owner of their own but sit beneath another."
            >
              <BusinessOrganizationTreeSelect
                asAt={lastDay ? addCalendarDays(lastDay, 1) : undefined}
                placing={id}
                asOwner
              />
            </Item>
          )}
        </Form>
      </Flex>
    </Modal>
  )
}

export default EndBusinessOrganizationForm
