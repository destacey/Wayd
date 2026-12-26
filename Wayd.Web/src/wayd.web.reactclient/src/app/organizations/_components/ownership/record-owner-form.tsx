'use client'

import { BusinessOrganizationTreeSelect } from '@/src/app/organizations/business-organizations/_components'
import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import { RecordOwnerPeriodDto } from '@/src/services/api/wayd.schemas'
import {
  type OwnershipSubject,
  useChangeRecordOwnerMutation,
  useCorrectRecordOwnerPeriodMutation,
} from '@/src/store/features/organizations/record-owners-api'
import { parseCalendarDate, toCalendarDate } from '@/src/utils'
import { DatePicker, Flex, Form, Modal, Typography } from 'antd'
import type { Dayjs } from 'dayjs'

const { Item } = Form
const { Text } = Typography

export interface RecordOwnerFormProps {
  subject: OwnershipSubject
  /** The recorded period to correct, or none to record a change of owner. */
  period?: RecordOwnerPeriodDto
  onFormComplete: () => void
  onFormCancel: () => void
}

interface RecordOwnerFormValues {
  organizationId: string
  start: Dayjs
  lastDay?: Dayjs | null
}

/**
 * Gives a record another owner from a day on, or corrects a period that was
 * recorded wrongly. A change keeps the owner before it in the history; a
 * correction rewrites what was recorded.
 */
const RecordOwnerForm = ({
  subject,
  period,
  onFormComplete,
  onFormCancel,
}: RecordOwnerFormProps) => {
  const messageApi = useMessage()
  const [changeOwner] = useChangeRecordOwnerMutation()
  const [correctPeriod] = useCorrectRecordOwnerPeriodMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<RecordOwnerFormValues>({
      onSubmit: async ({ organizationId, start, lastDay }) => {
        const day = toCalendarDate(start)
        if (period) {
          await correctPeriod({
            ...subject,
            periodId: period.id,
            request: { organizationId, start: day },
          }).unwrap()
          messageApi.success('Owner period corrected.')
        } else {
          await changeOwner({
            ...subject,
            request: {
              organizationId,
              effectiveOn: day,
              lastDay: lastDay ? toCalendarDate(lastDay) : null,
            },
          }).unwrap()
          messageApi.success('Owner changed.')
        }
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: period
        ? 'An error occurred while correcting the owner period. Please try again.'
        : 'An error occurred while changing the owner. Please try again.',
      fieldFor: (property) =>
        property.toLowerCase() === 'effectiveon' ? 'start' : undefined,
      permission: 'Permissions.BusinessOrganizations.View',
    })

  const start = Form.useWatch('start', form)

  return (
    <Modal
      title={period ? 'Correct Owner Period' : 'Change Owner'}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={period ? 'Correct' : 'Change'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap="small">
        <Text type="secondary">
          {period
            ? 'Use this when the owner or the start date was recorded wrongly. If the owner really changed, record a change instead. A new start date also changes when the period before it ends. To take back a change that will not happen, choose the owner of the period before, or the top of the tree when this is the first one.'
            : 'Everything beneath it gets the new owner too. Its history keeps the owner it had until then.'}
        </Text>
        <Form
          form={form}
          size="small"
          layout="vertical"
          name="record-owner-form"
          initialValues={
            period && {
              organizationId: period.organization.id,
              start: parseCalendarDate(period.start),
            }
          }
        >
          <Item
            label={period ? 'Start Date' : 'Effective Date'}
            name="start"
            extra="The first day it is the owner, past or future."
            rules={[{ required: true, message: 'Choose a date.' }]}
          >
            <DatePicker />
          </Item>
          <Item
            label="Business Organization"
            name="organizationId"
            extra="The organizations in the tree on that date."
            rules={[
              { required: true, message: 'Choose a business organization.' },
            ]}
          >
            <BusinessOrganizationTreeSelect
              asAt={start ? toCalendarDate(start) : period?.start}
              asOwner
            />
          </Item>
          {!period && (
            <Item
              label="Last Day"
              name="lastDay"
              extra="Optional. Afterwards the owner it had before is the owner again. An organization that has a last day of its own needs one here."
              dependencies={['start']}
              rules={[
                ({ getFieldValue }) => ({
                  validator: (_, lastDay?: Dayjs | null) => {
                    const first = getFieldValue('start') as Dayjs | undefined
                    return lastDay && first && lastDay.isBefore(first, 'day')
                      ? Promise.reject(
                          new Error('The last day cannot be before the first.'),
                        )
                      : Promise.resolve()
                  },
                }),
              ]}
            >
              <DatePicker />
            </Item>
          )}
        </Form>
      </Flex>
    </Modal>
  )
}

export default RecordOwnerForm
