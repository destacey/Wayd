'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  IsoDayOfWeek,
  KpiSnapshotFrequency,
  KpiSummaryDto,
} from '@/src/services/api/wayd.schemas'
import {
  KpiSubject,
  useChangeKpiSourceMutation,
  useGetKpiMetricsQuery,
} from '@/src/store/features/common/kpis-api'
import { toApiError, toFormErrors } from '@/src/utils'
import { parseCalendarDate } from '@/src/utils/calendar-date'
import { Form, Modal, Radio, Typography } from 'antd'
import { useState } from 'react'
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
  const {
    data: metrics = [],
    isLoading,
    isError,
    refetch,
  } = useGetKpiMetricsQuery(subject.subjectType)
  // Hidden once it is known that no metric measures this kind of record,
  // unless the KPI is computed already and may be returned to hand entry.
  const offersMetrics =
    !!kpi.metric || isLoading || isError || metrics.length > 0
  const [isChanged, setIsChanged] = useState(false)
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

  const initialWeekday =
    kpi.metric?.weekday && kpi.metric.weekday !== IsoDayOfWeek.None
      ? kpi.metric.weekday
      : IsoDayOfWeek.Sunday

  const initialValues: Partial<KpiSourceFormValues> = kpi.metric
    ? {
        source: 'metric',
        metricCode: kpi.metric.metricCode,
        frequency: kpi.metric.frequency,
        weekday: initialWeekday,
      }
    : { ...defaultMetricSourceValues, source: 'manual' }

  /** Whether the values differ from the KPI's source as it stands, so saving would do something. */
  const differsFromKpi = (values: Partial<KpiSourceFormValues>) => {
    if (!kpi.metric) return values.source === 'metric'
    if (values.source !== 'metric') return true
    return (
      values.metricCode !== kpi.metric.metricCode ||
      values.frequency !== kpi.metric.frequency ||
      (values.frequency === KpiSnapshotFrequency.Weekly &&
        values.weekday !== initialWeekday) ||
      !!values.backfillFrom
    )
  }

  return (
    <Modal
      title="Change Source"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid || !isChanged }}
      okText="Save"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
      width={560}
    >
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="kpi-source-form"
        // Read once when the dialog opens, so a refetch of the KPI behind it
        // never resets the person's choices.
        initialValues={initialValues}
        onValuesChange={(_, values) => setIsChanged(differsFromKpi(values))}
      >
        <Form.Item
          label="Values"
          name="source"
          extra={
            offersMetrics
              ? undefined
              : 'No metric measures this kind of record yet.'
          }
        >
          <Radio.Group
            options={[
              { value: 'manual', label: 'Entered by hand' },
              ...(offersMetrics
                ? [
                    {
                      value: 'metric',
                      label: 'Computed by Wayd from a metric',
                    },
                  ]
                : []),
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
                loadFailed={isError}
                onRetry={refetch}
                metricExtra={
                  !isLoading && !isError && fitting.length === 0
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
