'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  KpiMeasurementDto,
  KpiMeasurementWindowDto,
} from '@/src/services/api/wayd.schemas'
import {
  KpiTarget,
  useCorrectKpiMeasurementMutation,
} from '@/src/store/features/common/kpis-api'
import { toApiError, toFormErrors } from '@/src/utils'
import { Form, Input, InputNumber, Modal, Typography } from 'antd'
import { describeMeasurementTime, formatKpiValue } from './kpi-format'

const { Item } = Form
const { TextArea } = Input
const { Text } = Typography

export interface KpiCorrectionFormProps {
  target: KpiTarget
  measurementWindow: KpiMeasurementWindowDto
  /** The computed measurement to correct, or a corrected one to correct again. */
  measurement: KpiMeasurementDto
  prefix?: string
  suffix?: string
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * The value a correction starts from: two decimals, as the grid shows it, for
 * a value of 1 or more; three significant digits below that, so a small value
 * never starts as 0 and is overwritten by saving only a note.
 */
export const correctionStartValue = (value: number) =>
  Math.abs(value) >= 1
    ? Math.round(value * 100) / 100
    : Number(value.toPrecision(3))

interface KpiCorrectionFormValues {
  value: number
  note?: string
}

/**
 * Records a person's value in place of one Wayd computed. The computed value
 * is kept beside it, and resetting the measurement puts it back.
 */
const KpiCorrectionForm = ({
  target,
  measurementWindow,
  measurement,
  prefix,
  suffix,
  onFormComplete,
  onFormCancel,
}: KpiCorrectionFormProps) => {
  const messageApi = useMessage()
  const [correctMeasurement] = useCorrectKpiMeasurementMutation()
  const computedValue = measurement.computedValue ?? measurement.value

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<KpiCorrectionFormValues>({
      onSubmit: async (values, form) => {
        try {
          await correctMeasurement({
            ...target,
            measurementId: measurement.id,
            request: {
              value: values.value,
              note: values.note?.trim() || undefined,
            },
          }).unwrap()
          messageApi.success('Measurement corrected.')
          return true
        } catch (error) {
          const apiError = toApiError(error)
          if (apiError.status === 422 && apiError.errors) {
            form.setFields(toFormErrors(apiError.errors))
            messageApi.error('Correct the validation error(s) to continue.')
          } else {
            messageApi.error(
              apiError.detail ??
                'An error occurred while correcting the measurement. Please try again.',
            )
          }
          return false
        }
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        'An error occurred while correcting the measurement. Please try again.',
    })

  return (
    <Modal
      title="Correct Computed Value"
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
        name="kpi-correction-form"
        // Read once when the dialog opens, so a refetch of the KPI behind it
        // never resets what the person is typing.
        initialValues={{
          value: correctionStartValue(measurement.value),
          note: measurement.note ?? undefined,
        }}
      >
        <Item>
          <Text>
            {describeMeasurementTime(measurement, measurementWindow)}: Wayd
            computed {formatKpiValue(computedValue, prefix, suffix)}
            {measurement.sampleSize != null &&
              ` from ${measurement.sampleSize} items`}
            . Your value replaces it on the scorecard, and recalculating leaves
            it alone; reset the measurement to go back to the computed value.
          </Text>
        </Item>
        <Item
          label="Value"
          name="value"
          rules={[{ required: true, message: 'A value is required' }]}
          extra="The raw value — not a percentage worked out from it."
        >
          <InputNumber
            style={{ width: '100%' }}
            prefix={prefix}
            suffix={suffix}
          />
        </Item>
        <Item
          label="Note"
          name="note"
          rules={[{ max: 1024 }]}
          extra="Why the computed value was wrong."
        >
          <TextArea
            autoSize={{ minRows: 2, maxRows: 6 }}
            showCount
            maxLength={1024}
          />
        </Item>
      </Form>
    </Modal>
  )
}

export default KpiCorrectionForm
