'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  KpiMeasurementWindowDto,
  KpiMetricSourceDto,
  KpiSnapshotRun,
} from '@/src/services/api/wayd.schemas'
import {
  KpiTarget,
  useBackfillKpiMutation,
} from '@/src/store/features/common/kpis-api'
import { toApiError, toFormErrors } from '@/src/utils'
import { parseCalendarDate, toCalendarDate } from '@/src/utils/calendar-date'
import { DatePicker, Form, Modal } from 'antd'
import dayjs, { Dayjs } from 'dayjs'
import { useEffect } from 'react'
import { describeSchedule } from './kpi-format'

const { Item } = Form

export interface KpiBackfillFormProps {
  target: KpiTarget
  measurementWindow: KpiMeasurementWindowDto
  metric: KpiMetricSourceDto
  onFormComplete: () => void
  onFormCancel: () => void
}

interface KpiBackfillFormValues {
  from: Dayjs
}

/** What a backfill or a source change computed, for its success message. */
export const describeSnapshotRun = (run: KpiSnapshotRun): string => {
  const recorded =
    run.recorded === 1 ? '1 value computed' : `${run.recorded} values computed`
  if (run.noValue === 0) return `${recorded}.`
  const gaps =
    run.noValue === 1
      ? '1 day had no value'
      : `${run.noValue} days had no value`
  return `${recorded}; ${gaps}.`
}

/**
 * Computes a metric-sourced KPI's history from a chosen day, one value per
 * snapshot day. Days already measured are skipped, and values past the settle
 * period are written final.
 */
const KpiBackfillForm = ({
  target,
  measurementWindow,
  metric,
  onFormComplete,
  onFormCancel,
}: KpiBackfillFormProps) => {
  const messageApi = useMessage()
  const [backfill] = useBackfillKpiMutation()
  const anchor = measurementWindow.anchorDate
    ? parseCalendarDate(measurementWindow.anchorDate)
    : undefined

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<KpiBackfillFormValues>({
      onSubmit: async (values, form) => {
        try {
          const run = await backfill({
            ...target,
            request: { from: toCalendarDate(values.from) },
          }).unwrap()
          messageApi.success(describeSnapshotRun(run))
          return true
        } catch (error) {
          const apiError = toApiError(error)
          if (apiError.status === 422 && apiError.errors) {
            form.setFields(toFormErrors(apiError.errors))
            messageApi.error('Correct the validation error(s) to continue.')
          } else {
            messageApi.error(
              apiError.detail ??
                'An error occurred while computing the history. Please try again.',
            )
          }
          return false
        }
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        'An error occurred while computing the history. Please try again.',
    })

  const anchorDate = measurementWindow.anchorDate
  useEffect(() => {
    if (anchorDate) form.setFieldsValue({ from: parseCalendarDate(anchorDate) })
  }, [anchorDate, form])

  return (
    <Modal
      title="Backfill History"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Compute"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Form form={form} size="small" layout="vertical" name="kpi-backfill-form">
        <Item
          label="Compute from"
          name="from"
          rules={[{ required: true, message: 'A start day is required' }]}
          extra={`One value per snapshot day (${describeSchedule(metric).toLowerCase()}) up to yesterday, at most three years of weekly values. Days already measured are skipped.`}
        >
          <DatePicker
            style={{ width: '100%' }}
            format="MMM D, YYYY"
            disabledDate={(day) =>
              (!!anchor && day.isBefore(anchor, 'day')) ||
              !day.isBefore(dayjs(), 'day')
            }
          />
        </Item>
      </Form>
    </Modal>
  )
}

export default KpiBackfillForm
