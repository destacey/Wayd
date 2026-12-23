'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import { BusinessOrganizationParentPeriodDto } from '@/src/services/api/wayd.schemas'
import {
  useCorrectBusinessOrganizationParentPeriodMutation,
  useMoveBusinessOrganizationMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import { parseCalendarDate, toCalendarDate } from '@/src/utils'
import { DatePicker, Flex, Form, Modal, Typography } from 'antd'
import type { Dayjs } from 'dayjs'
import { BusinessOrganizationTreeSelect } from '../../_components'

const { Item } = Form
const { Text } = Typography

export interface PlaceBusinessOrganizationFormProps {
  organization: { id: string; name: string }
  /** The recorded period to correct, or none to record a move. */
  period?: BusinessOrganizationParentPeriodDto
  onFormComplete: () => void
  onFormCancel: () => void
}

interface PlaceBusinessOrganizationFormValues {
  parentId: string
  start: Dayjs
}

/**
 * Moves an organization beneath another parent from a day on, or corrects a
 * period that was recorded wrongly. A move keeps the period before it; a
 * correction rewrites what was recorded.
 */
const PlaceBusinessOrganizationForm = ({
  organization,
  period,
  onFormComplete,
  onFormCancel,
}: PlaceBusinessOrganizationFormProps) => {
  const messageApi = useMessage()
  const [moveOrganization] = useMoveBusinessOrganizationMutation()
  const [correctPeriod] = useCorrectBusinessOrganizationParentPeriodMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<PlaceBusinessOrganizationFormValues>({
      onSubmit: async ({ parentId, start }) => {
        const day = toCalendarDate(start)
        if (period) {
          await correctPeriod({
            id: organization.id,
            periodId: period.id,
            request: { parentId, start: day },
          }).unwrap()
          messageApi.success('Parent period corrected.')
        } else {
          await moveOrganization({
            id: organization.id,
            request: { parentId, effectiveOn: day },
          }).unwrap()
          messageApi.success(`${organization.name} moved.`)
        }
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: period
        ? 'An error occurred while correcting the parent period. Please try again.'
        : `An error occurred while moving ${organization.name}. Please try again.`,
      fieldFor: (property) =>
        property.toLowerCase() === 'effectiveon' ? 'start' : undefined,
      permission: 'Permissions.BusinessOrganizations.Manage',
    })

  const start = Form.useWatch('start', form)

  return (
    <Modal
      title={period ? 'Correct Parent Period' : `Move ${organization.name}`}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={period ? 'Correct' : 'Move'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap="small">
        <Text type="secondary">
          {period
            ? 'Use this when the parent or the start date was recorded wrongly. If the organization really moved, record a move instead. A new start date also changes when the period before it ends.'
            : 'Everything beneath it moves with it. Its history keeps the parent it had until then.'}
        </Text>
        <Form
          form={form}
          size="small"
          layout="vertical"
          name="place-business-organization-form"
          initialValues={
            period && {
              parentId: period.parent.id,
              start: parseCalendarDate(period.start),
            }
          }
        >
          <Item
            label={period ? 'Start Date' : 'Effective Date'}
            name="start"
            extra="The first day beneath the parent, past or future."
            rules={[{ required: true, message: 'Choose a date.' }]}
          >
            <DatePicker />
          </Item>
          <Item
            label={period ? 'Parent' : 'New Parent'}
            name="parentId"
            extra="The organizations in the tree on that date."
            rules={[{ required: true, message: 'Choose a parent.' }]}
          >
            <BusinessOrganizationTreeSelect
              asAt={start ? toCalendarDate(start) : period?.start}
              placing={organization.id}
            />
          </Item>
        </Form>
      </Flex>
    </Modal>
  )
}

export default PlaceBusinessOrganizationForm
