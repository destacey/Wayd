'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import { IsoDayOfWeek, KpiSummaryDto } from '@/src/services/api/wayd.schemas'
import {
  KpiSubject,
  useChangeKpiSourceMutation,
  useGetKpiMetricsQuery,
} from '@/src/store/features/common/kpis-api'
import { toApiError, toFormErrors } from '@/src/utils'
import { parseCalendarDate } from '@/src/utils/calendar-date'
import { Form, Modal, Radio, Typography } from 'antd'
import { useEffect } from 'react'
import { describeSnapshotRun } from './kpi-backfill-form'
import { describeWindow } from './kpi-format'
import KpiMetricSourceFields, {
  defaultMetricSourceValues,
  KpiMetricSourceValues,
  metricErrorsOnField,
  toBackfillFrom,
  toMetricSourceRequest,
} from './kpi-metric-source-fields'

const { Paragraph } = Typography

export interface KpiSourceFormProps {
  subject: KpiSubject
  kpi: KpiSummaryDto
  onFormComplete: () => void
  onFormCancel: () => void
}

interface KpiSourceFormValues extends KpiMetricSourceValues {
  source: 'manual' | 'metric'
}

/**
 * Switches a KPI between values entered by hand and values Wayd computes from
 * a metric, or changes its metric or schedule. Its measurements are kept
 * either way. The KPI's window stays as it is, so only metrics measured over
 * that window are offered.
 */
const KpiSourceForm = ({
  subject,
  kpi,
  onFormComplete,
  onFormCancel,
}: KpiSourceFormProps) => {
  const messageApi = useMessage()
  const { data: metrics = [], isLoading } = useGetKpiMetricsQuery(
    subject.subjectType,
  )
  const [changeSource] = useChangeKpiSourceMutation()
  const target = { ...subject, kpiId: kpi.id }
  const fitting = metrics.filter((m) =>
    m.supportedWindows.includes(kpi.window.kind),
  )

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<KpiSourceFormValues>({
      onSubmit: async (values, form) => {
        const computed = values.source === 'metric'
        try {
          const run = await changeSource({
            ...target,
            request: computed
              ? {
                  metric: toMetricSourceRequest(values),
                  backfillFrom: toBackfillFrom(values),
                }
              : {},
          }).unwrap()
          messageApi.success(
            computed
              ? run.recorded > 0 || run.noValue > 0
                ? `Source changed. ${describeSnapshotRun(run)}`
                : 'Source changed.'
              : 'The KPI is entered by hand again.',
          )
          return true
        } catch (error) {
          const apiError = toApiError(error)
          if (apiError.status === 422 && apiError.errors) {
            form.setFields(
              toFormErrors(apiError.errors, { fieldFor: metricErrorsOnField }),
            )
            messageApi.error('Correct the validation error(s) to continue.')
          } else {
            messageApi.error(
              apiError.detail ??
                "An error occurred while changing the KPI's source. Please try again.",
            )
          }
          return false
        }
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        "An error occurred while changing the KPI's source. Please try again.",
    })

  useEffect(() => {
    form.setFieldsValue(
      kpi.metric
        ? {
            source: 'metric',
            metricCode: kpi.metric.metricCode,
            frequency: kpi.metric.frequency,
            weekday:
              kpi.metric.weekday && kpi.metric.weekday !== IsoDayOfWeek.None
                ? kpi.metric.weekday
                : IsoDayOfWeek.Sunday,
          }
        : { ...defaultMetricSourceValues, source: 'manual' },
    )
  }, [kpi, form])

  return (
    <Modal
      title="Change Source"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Save"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
      width={560}
    >
      <Form form={form} size="small" layout="vertical" name="kpi-source-form">
        <Form.Item label="Values" name="source">
          <Radio.Group
            options={[
              { value: 'manual', label: 'Entered by hand' },
              { value: 'metric', label: 'Computed by Wayd from a metric' },
            ]}
          />
        </Form.Item>
        {/* shouldUpdate rather than Form.useWatch: a watch on an item that
            mounts later reads a stale value. */}
        <Form.Item
          noStyle
          shouldUpdate={(prev, next) => prev.source !== next.source}
        >
          {({ getFieldValue }) =>
            getFieldValue('source') === 'metric' ? (
              <KpiMetricSourceFields
                metrics={fitting}
                isLoading={isLoading}
                metricExtra={
                  !isLoading && fitting.length === 0
                    ? `No metric is measured over this KPI's window (${describeWindow(kpi.window)}). Close it and add a new KPI to compute it.`
                    : `Only metrics measured over this KPI's window (${describeWindow(kpi.window)}) are offered. Its measurements are kept.`
                }
                earliestBackfill={
                  kpi.window.anchorDate
                    ? parseCalendarDate(kpi.window.anchorDate)
                    : undefined
                }
              />
            ) : (
              kpi.metric && (
                <Paragraph type="secondary">
                  Wayd stops computing it. What it computed stays as history,
                  and new values are recorded by hand.
                </Paragraph>
              )
            )
          }
        </Form.Item>
      </Form>
    </Modal>
  )
}

export default KpiSourceForm
