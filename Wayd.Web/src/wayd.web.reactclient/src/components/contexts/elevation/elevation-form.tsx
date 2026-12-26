'use client'

import {
  Alert,
  Checkbox,
  Flex,
  Form,
  Input,
  Modal,
  Radio,
  Typography,
} from 'antd'
import { useState } from 'react'
import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import type {
  AccessElevationDto,
  ElevationArea,
  ElevationDuration,
} from '@/src/services/api/wayd.schemas'
import {
  useAddElevationAreasMutation,
  useStartElevationMutation,
} from '@/src/store/features/user-management/elevation-api'

const { Item } = Form
const { TextArea } = Input
const { Text } = Typography

const REASON_MAX_LENGTH = 512

export interface ElevationFormProps {
  elevation: AccessElevationDto
  /** Starts selected, when the user may elevate it and has not yet. */
  initialArea?: ElevationArea
  onFormComplete: () => void
  onFormCancel: () => void
}

interface ElevationFormValues {
  areas: ElevationArea[]
  reason: string
  duration: ElevationDuration
}

/**
 * Turns on admin access to the hidden records of the chosen areas. While it is
 * on, adds areas to it, which needs no new reason and does not move its end.
 */
const ElevationForm = ({
  elevation: latest,
  initialArea,
  onFormComplete,
  onFormCancel,
}: ElevationFormProps) => {
  const messageApi = useMessage()
  const [startElevation] = useStartElevationMutation()
  const [addAreas] = useAddElevationAreasMutation()

  // Fixed when the form opens, so an elevation that ends meanwhile does not
  // swap the fields under the user; the API refuses what no longer applies.
  const [elevation] = useState(latest)
  const isAdding = !!elevation.active
  const offered = elevation.availableAreas.filter(
    (area) => !elevation.active?.areas.includes(area.code),
  )
  const offeredCodes = offered.map((area) => area.code)

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<ElevationFormValues>({
      onSubmit: async ({ areas, reason, duration }) => {
        if (isAdding) {
          await addAreas({ areas }).unwrap()
          messageApi.success('Areas added to your admin access.')
        } else {
          await startElevation({ areas, reason, duration }).unwrap()
          messageApi.success('Admin access is on.')
        }
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        'An error occurred while turning on admin access. Please try again.',
    })
  const selected = Form.useWatch('areas', form) ?? []

  return (
    <Modal
      title={isAdding ? 'Add Areas' : 'Turn On Admin Access'}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={isAdding ? 'Add' : 'Turn On'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="elevation-form"
        initialValues={{
          areas:
            initialArea && offeredCodes.includes(initialArea)
              ? [initialArea]
              : [],
        }}
      >
        <Alert
          type="info"
          showIcon
          style={{ marginBottom: 16 }}
          title={
            isAdding
              ? 'The time your admin access ends does not change. The areas you add are recorded in your activity.'
              : 'Shows you records hidden from everyone but the people on them, in every browser you are signed in to. It is recorded in your activity with your reason.'
          }
        />
        <Item label="Areas" required style={{ marginBottom: 16 }}>
          {offered.length > 1 && (
            <Checkbox
              checked={selected.length === offered.length}
              indeterminate={
                selected.length > 0 && selected.length < offered.length
              }
              onChange={(e) => {
                form.setFieldValue(
                  'areas',
                  e.target.checked ? offeredCodes : [],
                )
                form.validateFields(['areas']).catch(() => {})
              }}
              style={{ marginBottom: 8 }}
            >
              All areas
            </Checkbox>
          )}
          <Item
            name="areas"
            noStyle
            rules={[
              {
                required: true,
                type: 'array',
                min: 1,
                message: 'Choose at least one area',
              },
            ]}
          >
            <Checkbox.Group>
              <Flex vertical gap={8}>
                {offered.map((area) => (
                  <Checkbox key={area.code} value={area.code}>
                    {area.name} <Text type="secondary">{area.description}</Text>
                  </Checkbox>
                ))}
              </Flex>
            </Checkbox.Group>
          </Item>
        </Item>
        {!isAdding && (
          <>
            <Item
              name="reason"
              label="Reason"
              rules={[
                {
                  required: true,
                  whitespace: true,
                  message: 'Reason is required',
                },
                { max: REASON_MAX_LENGTH },
              ]}
            >
              <TextArea
                autoSize={{ minRows: 2, maxRows: 4 }}
                maxLength={REASON_MAX_LENGTH}
                showCount
              />
            </Item>
            <Item
              name="duration"
              label="Duration"
              rules={[{ required: true, message: 'Choose a duration' }]}
            >
              <Radio.Group
                optionType="button"
                options={elevation.durations.map((duration) => ({
                  value: duration.code,
                  label: duration.name,
                }))}
              />
            </Item>
          </>
        )}
      </Form>
    </Modal>
  )
}

export default ElevationForm
