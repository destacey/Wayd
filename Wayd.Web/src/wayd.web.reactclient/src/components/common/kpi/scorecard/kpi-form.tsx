'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  KpiAtRiskKind,
  KpiExpressedAs,
  KpiMetricDto,
  KpiRollingUnit,
  KpiSummaryDto,
  KpiTargetDirection,
  KpiTargetKind,
  KpiWindowKind,
  KpiWindowRequest,
} from '@/src/services/api/wayd.schemas'
import {
  KpiSubject,
  useAddKpiMutation,
  useGetKpiCategoriesQuery,
  useGetKpiMetricsQuery,
  useUpdateKpiMutation,
} from '@/src/store/features/common/kpis-api'
import { toApiError, toFormErrors } from '@/src/utils'
import { parseCalendarDate, toCalendarDate } from '@/src/utils/calendar-date'
import {
  DatePicker,
  Divider,
  Flex,
  Form,
  Input,
  InputNumber,
  Modal,
  Radio,
  Select,
} from 'antd'
import { Dayjs } from 'dayjs'
import { useEffect, useState } from 'react'
import { describeSchedule } from './kpi-format'
import KpiMetricSourceFields, {
  defaultMetricSourceValues,
  KpiMetricSourceValues,
  metricErrorsOnField,
  toBackfillFrom,
  toMetricSourceRequest,
} from './kpi-metric-source-fields'

const { Item } = Form

/**
 * Puts an error on the field that holds it: either end of the baseline window
 * (`baseline.windowStart`) on its range picker, and the measurement window's
 * parts (`window.anchorDate`) on theirs.
 */
const errorsOnField = (key: string) => {
  if (/(^|\.)window(Start|End)$/i.test(key)) return 'baselineWindow'
  if (/(^|\.)window\.kind$/i.test(key)) return 'windowKind'
  if (/(^|\.)window\.anchorDate$/i.test(key)) return 'windowAnchorDate'
  if (/(^|\.)window\.rolling(Count|Unit)$/i.test(key))
    return 'windowRollingCount'
  return metricErrorsOnField(key)
}
const { TextArea } = Input
const { RangePicker } = DatePicker

export interface KpiFormProps {
  subject: KpiSubject
  /** The KPI to edit, or none to add one at the end of the scorecard. */
  kpi?: KpiSummaryDto
  onFormComplete: () => void
  onFormCancel: () => void
}

type KpiSourceChoice = 'manual' | 'metric'

/** The windows a metric can be measured over, before one is chosen. */
const metricWindowKinds: KpiWindowKind[] = [
  KpiWindowKind.Cumulative,
  KpiWindowKind.Rolling,
]

interface KpiFormValues extends KpiMetricSourceValues {
  source?: KpiSourceChoice
  name: string
  description?: string
  categoryId?: string
  prefix?: string
  suffix?: string
  expressedAs: KpiExpressedAs
  direction: KpiTargetDirection
  baselineValue?: number | null
  baselineWindow?: [Dayjs, Dayjs] | null
  targetKind: KpiTargetKind
  targetValue: number
  atRiskKind?: KpiAtRiskKind | 'none'
  atRiskValue?: number | null
  windowKind: KpiWindowKind
  windowAnchorDate?: Dayjs | null
  windowRollingCount?: number | null
  rollingAverageOf?: number | null
}

const windowOptions = [
  {
    value: KpiWindowKind.PerPeriod,
    label: 'Per period — each value is for its own sprint, week or month',
  },
  {
    value: KpiWindowKind.Cumulative,
    label: 'Cumulative — each value covers a start date to the day it is taken',
  },
  {
    value: KpiWindowKind.Rolling,
    label: 'Rolling — each value covers the days before the day it is taken',
  },
  {
    value: KpiWindowKind.PointInTime,
    label: 'Point in time — each value is the state at a moment',
  },
]

const expressedAsOptions = [
  { value: KpiExpressedAs.Value, label: 'Value' },
  { value: KpiExpressedAs.ChangeFromBaseline, label: 'Change from baseline' },
  { value: KpiExpressedAs.ProgressToTarget, label: 'Progress to target' },
]

const atRiskOptions = [
  { value: 'none', label: 'None' },
  { value: KpiAtRiskKind.Absolute, label: 'A value' },
  {
    value: KpiAtRiskKind.ProgressToTarget,
    label: 'A share of the way to target',
  },
]

const blankToUndefined = (value?: string) => value?.trim() || undefined

/**
 * Adds a KPI to a record's scorecard, or changes one. An edit saves the details
 * and the goal together, so it succeeds or fails as a whole; the server records
 * only the parts that changed in the KPI's history.
 */
const KpiForm = ({
  subject,
  kpi,
  onFormComplete,
  onFormCancel,
}: KpiFormProps) => {
  const messageApi = useMessage()
  const isEdit = kpi !== undefined
  const action = isEdit ? 'updating' : 'adding'

  const { data: categories = [] } = useGetKpiCategoriesQuery({
    includeInactive: isEdit,
  })
  const {
    data: metrics = [],
    isLoading: metricsLoading,
    isError: metricsFailed,
    refetch: refetchMetrics,
  } = useGetKpiMetricsQuery(subject.subjectType, { skip: isEdit })
  // Offered while the list loads or after it failed, so a retry can fill it;
  // hidden once it is known that no metric measures this kind of record.
  const offersMetrics = metricsLoading || metricsFailed || metrics.length > 0
  const [addKpi] = useAddKpiMutation()
  // Set once the person picks a direction, so choosing a metric leaves it alone.
  const [directionChosen, setDirectionChosen] = useState(false)
  const [updateKpi] = useUpdateKpiMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<KpiFormValues>({
      onSubmit: async (values, form) => {
        const details = {
          name: values.name.trim(),
          description: blankToUndefined(values.description),
          categoryId: values.categoryId || undefined,
          prefix: blankToUndefined(values.prefix),
          suffix: blankToUndefined(values.suffix),
          expressedAs: values.expressedAs,
        }
        const hasAtRisk = values.atRiskKind && values.atRiskKind !== 'none'
        const target = {
          direction: values.direction,
          kind: values.targetKind,
          value: values.targetValue,
          atRiskKind: hasAtRisk
            ? (values.atRiskKind as KpiAtRiskKind)
            : undefined,
          atRiskValue: hasAtRisk
            ? (values.atRiskValue ?? undefined)
            : undefined,
        }
        const baseline = {
          value: values.baselineValue ?? undefined,
          windowStart: values.baselineWindow
            ? toCalendarDate(values.baselineWindow[0])
            : undefined,
          windowEnd: values.baselineWindow
            ? toCalendarDate(values.baselineWindow[1])
            : undefined,
        }

        const measurementWindow: KpiWindowRequest = {
          kind: values.windowKind,
          anchorDate:
            values.windowKind === KpiWindowKind.Cumulative &&
            values.windowAnchorDate
              ? toCalendarDate(values.windowAnchorDate)
              : undefined,
          rollingCount:
            values.windowKind === KpiWindowKind.Rolling
              ? (values.windowRollingCount ?? undefined)
              : undefined,
          rollingUnit:
            values.windowKind === KpiWindowKind.Rolling
              ? KpiRollingUnit.Days
              : undefined,
        }
        const rollingAverageOf =
          values.windowKind === KpiWindowKind.PerPeriod
            ? (values.rollingAverageOf ?? undefined)
            : undefined
        const computed = !kpi && values.source === 'metric'

        try {
          const request = {
            ...details,
            baseline,
            target,
            window: measurementWindow,
            rollingAverageOf,
          }
          if (kpi) {
            await updateKpi({ ...subject, kpiId: kpi.id, request }).unwrap()
            messageApi.success('KPI updated.')
          } else {
            await addKpi({
              ...subject,
              request: computed
                ? {
                    ...request,
                    metric: toMetricSourceRequest(values),
                    backfillFrom: toBackfillFrom(values),
                  }
                : request,
            }).unwrap()
            messageApi.success('KPI added.')
          }
          return true
        } catch (error) {
          const apiError = toApiError(error)
          if (apiError.status === 422 && apiError.errors) {
            form.setFields(
              toFormErrors(apiError.errors, { fieldFor: errorsOnField }),
            )
            messageApi.error('Correct the validation error(s) to continue.')
          } else {
            messageApi.error(
              apiError.detail ??
                `An error occurred while ${action} the KPI. Please try again.`,
            )
          }
          return false
        }
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage: `An error occurred while ${action} the KPI. Please try again.`,
    })

  useEffect(() => {
    if (!kpi) {
      form.setFieldsValue({
        ...defaultMetricSourceValues,
        source: 'manual',
        expressedAs: KpiExpressedAs.Value,
        direction: KpiTargetDirection.Increase,
        targetKind: KpiTargetKind.Absolute,
        atRiskKind: 'none',
        windowKind: KpiWindowKind.PerPeriod,
      })
      return
    }
    const goal = kpi.goal
    form.setFieldsValue({
      name: kpi.name,
      description: kpi.description ?? undefined,
      categoryId: kpi.category?.id,
      prefix: kpi.prefix ?? undefined,
      suffix: kpi.suffix ?? undefined,
      expressedAs: kpi.expressedAs,
      direction: goal.direction,
      baselineValue: goal.baselineValue,
      baselineWindow:
        goal.baselineWindowStart && goal.baselineWindowEnd
          ? [
              parseCalendarDate(goal.baselineWindowStart),
              parseCalendarDate(goal.baselineWindowEnd),
            ]
          : null,
      targetKind: goal.targetKind,
      targetValue: goal.targetValue,
      atRiskKind: goal.atRiskKind ?? 'none',
      atRiskValue: goal.atRiskValue,
      windowKind: kpi.window.kind,
      windowAnchorDate: kpi.window.anchorDate
        ? parseCalendarDate(kpi.window.anchorDate)
        : null,
      windowRollingCount: kpi.window.rollingCount,
      rollingAverageOf: kpi.rollingAverageOf,
    })
  }, [kpi, form])

  const targetKind = Form.useWatch('targetKind', form)
  const atRiskKind = Form.useWatch('atRiskKind', form)

  /** The windows a KPI from these choices may take: any for hand entry. */
  const allowedWindowsFor = (
    source: KpiSourceChoice | undefined,
    metricCode: string | undefined,
  ) =>
    !isEdit && source === 'metric'
      ? (metrics.find((m) => m.code === metricCode)?.supportedWindows ??
        metricWindowKinds)
      : undefined

  // Offers the metric's unit, direction and window, which the person may
  // still change; a window it cannot be measured over is replaced.
  // A suffix or direction the person already chose is kept.
  const applyMetric = (metric: KpiMetricDto | undefined) => {
    if (!metric) return
    const keepWindow = metric.supportedWindows.includes(
      form.getFieldValue('windowKind'),
    )
    const window = metric.defaultWindow
    const suffix: string | undefined = form.getFieldValue('suffix')
    form.setFieldsValue({
      ...(metric.unit && !suffix?.trim() ? { suffix: metric.unit } : {}),
      ...(directionChosen ? {} : { direction: metric.direction }),
      ...(keepWindow
        ? {}
        : {
            windowKind: window.kind,
            windowAnchorDate: window.anchorDate
              ? parseCalendarDate(window.anchorDate)
              : null,
            windowRollingCount: window.rollingCount,
          }),
    })
  }

  // Returning to a metric chosen earlier offers its window again, since the
  // window may have changed while the KPI was entered by hand.
  const onSourceChange = (choice: KpiSourceChoice) => {
    if (choice !== 'metric') return
    const retained = metrics.find(
      (m) => m.code === form.getFieldValue('metricCode'),
    )
    if (retained) {
      applyMetric(retained)
      return
    }
    if (!metricWindowKinds.includes(form.getFieldValue('windowKind')))
      form.setFieldsValue({
        windowKind: KpiWindowKind.Rolling,
        windowRollingCount: 90,
      })
  }

  // The window is fixed once the KPI has measurements: they were recorded under it.
  const windowLocked = isEdit && kpi.recentValues.length > 0

  const categoryOptions = categories
    .filter((c) => c.isActive || c.id === kpi?.category?.id)
    .map((c) => ({ value: c.id, label: c.name }))

  return (
    <Modal
      title={isEdit ? 'Edit KPI' : 'Add KPI'}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText={isEdit ? 'Save' : 'Add'}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
      width={640}
    >
      <Form form={form} size="small" layout="vertical" name="kpi-form">
        <Item
          label="Name"
          name="name"
          rules={[
            { required: true, message: 'Name is required' },
            { max: 128 },
          ]}
        >
          <Input showCount maxLength={128} />
        </Item>
        <Item label="Description" name="description" rules={[{ max: 1024 }]}>
          <TextArea
            autoSize={{ minRows: 2, maxRows: 6 }}
            showCount
            maxLength={1024}
          />
        </Item>
        <Flex gap={12} wrap>
          <Item
            label="Category"
            name="categoryId"
            style={{ flex: '1 1 200px' }}
          >
            <Select
              allowClear
              options={categoryOptions}
              placeholder="Uncategorized"
            />
          </Item>
          <Item
            label="Prefix"
            name="prefix"
            rules={[{ max: 16 }]}
            style={{ width: 90 }}
          >
            <Input placeholder="$" maxLength={16} />
          </Item>
          <Item
            label="Suffix"
            name="suffix"
            rules={[{ max: 16 }]}
            style={{ width: 120 }}
          >
            <Input placeholder="days" maxLength={16} />
          </Item>
        </Flex>
        <Item
          label="Show as"
          name="expressedAs"
          extra="Which reading the scorecard leads with. Measurements are always the raw value."
        >
          <Select options={expressedAsOptions} />
        </Item>

        <Divider titlePlacement="start" plain>
          Source
        </Divider>
        {isEdit ? (
          <Item
            label="Values"
            extra="Change it from the KPI's actions menu, with Change Source."
          >
            {kpi.metric
              ? `Computed from ${kpi.metric.metricName} (${describeSchedule(kpi.metric)})`
              : 'Entered by hand'}
          </Item>
        ) : !offersMetrics ? (
          <Item
            label="Values"
            extra="No metric measures this kind of record yet, so its values are recorded by hand."
          >
            Entered by hand
          </Item>
        ) : (
          <>
            <Item label="Values" name="source">
              <Radio.Group
                onChange={(e) => onSourceChange(e.target.value)}
                options={[
                  { value: 'manual', label: 'Entered by hand' },
                  { value: 'metric', label: 'Computed by Wayd from a metric' },
                ]}
              />
            </Item>
            {/* shouldUpdate rather than Form.useWatch: a watch on an item that
                mounts later, such as the metric list, reads a stale value. */}
            <Item
              noStyle
              shouldUpdate={(prev, next) =>
                prev.source !== next.source ||
                prev.windowKind !== next.windowKind ||
                prev.windowAnchorDate !== next.windowAnchorDate
              }
            >
              {({ getFieldValue }) => {
                if (getFieldValue('source') !== 'metric') return null
                // A cumulative KPI's history starts no earlier than its anchor.
                const anchor: Dayjs | null | undefined =
                  getFieldValue('windowKind') === KpiWindowKind.Cumulative
                    ? getFieldValue('windowAnchorDate')
                    : undefined
                return (
                  <KpiMetricSourceFields
                    metrics={metrics}
                    isLoading={metricsLoading}
                    loadFailed={metricsFailed}
                    onRetry={refetchMetrics}
                    onMetricChange={applyMetric}
                    earliestBackfill={anchor ?? undefined}
                    metricExtra="Choosing one offers its unit and direction, which you can change."
                  />
                )
              }}
            </Item>
          </>
        )}

        <Divider titlePlacement="start" plain>
          Goal
        </Divider>
        <Item label="Direction" name="direction" rules={[{ required: true }]}>
          <Radio.Group
            onChange={() => setDirectionChosen(true)}
            options={[
              { value: KpiTargetDirection.Increase, label: 'Higher is better' },
              { value: KpiTargetDirection.Decrease, label: 'Lower is better' },
            ]}
          />
        </Item>
        <Flex gap={12} wrap>
          <Item
            label="Baseline"
            name="baselineValue"
            style={{ flex: '1 1 140px' }}
            extra="Where it started. Needed for a relative target."
          >
            <InputNumber style={{ width: '100%' }} />
          </Item>
          <Item
            label="Baseline taken over"
            name="baselineWindow"
            style={{ flex: '2 1 240px' }}
          >
            <RangePicker style={{ width: '100%' }} format="MMM D, YYYY" />
          </Item>
        </Flex>
        <Flex gap={12} wrap align="flex-start">
          <Item label="Target" name="targetKind" style={{ flex: '2 1 240px' }}>
            <Radio.Group
              options={[
                { value: KpiTargetKind.Absolute, label: 'A value' },
                { value: KpiTargetKind.RelativeChange, label: 'A % change' },
              ]}
            />
          </Item>
          <Item
            label={
              targetKind === KpiTargetKind.RelativeChange
                ? 'Change (%)'
                : 'Target value'
            }
            name="targetValue"
            rules={[{ required: true, message: 'Target is required' }]}
            style={{ flex: '1 1 140px' }}
          >
            <InputNumber style={{ width: '100%' }} />
          </Item>
        </Flex>
        <Flex gap={12} wrap align="flex-start">
          <Item
            label="At risk"
            name="atRiskKind"
            style={{ flex: '2 1 240px' }}
            extra="Short of the target but past this line reads At Risk rather than Unhealthy."
          >
            <Select options={atRiskOptions} />
          </Item>
          {atRiskKind && atRiskKind !== 'none' && (
            <Item
              label={
                atRiskKind === KpiAtRiskKind.ProgressToTarget
                  ? 'Share of the way (%)'
                  : 'At-risk value'
              }
              name="atRiskValue"
              rules={[{ required: true, message: 'A value is required' }]}
              style={{ flex: '1 1 140px' }}
            >
              <InputNumber style={{ width: '100%' }} />
            </Item>
          )}
        </Flex>

        <Divider titlePlacement="start" plain>
          Measurements
        </Divider>
        <Item
          noStyle
          shouldUpdate={(prev, next) =>
            prev.source !== next.source ||
            prev.metricCode !== next.metricCode ||
            prev.windowKind !== next.windowKind
          }
        >
          {({ getFieldValue }) => {
            const windowKind: KpiWindowKind | undefined =
              getFieldValue('windowKind')
            const allowedWindows = allowedWindowsFor(
              getFieldValue('source'),
              getFieldValue('metricCode'),
            )
            return (
              <>
                <Item
                  label="Each value covers"
                  name="windowKind"
                  rules={[{ required: true }]}
                  extra={
                    windowLocked
                      ? 'Fixed now that the KPI has measurements. Close it and add a new one to measure differently.'
                      : 'Cannot change once the KPI has measurements.'
                  }
                >
                  <Select
                    options={
                      allowedWindows
                        ? windowOptions.filter((o) =>
                            allowedWindows.includes(o.value),
                          )
                        : windowOptions
                    }
                    disabled={windowLocked}
                  />
                </Item>
                {windowKind === KpiWindowKind.Cumulative && (
                  <Item
                    label="Counting from"
                    name="windowAnchorDate"
                    rules={[
                      { required: true, message: 'A start date is required' },
                    ]}
                  >
                    <DatePicker
                      style={{ width: '100%' }}
                      format="MMM D, YYYY"
                      disabled={windowLocked}
                    />
                  </Item>
                )}
                {windowKind === KpiWindowKind.Rolling && (
                  <Item
                    label="Over the last"
                    name="windowRollingCount"
                    rules={[
                      { required: true, message: 'How many days is required' },
                      { type: 'number', min: 1, max: 3660 },
                    ]}
                  >
                    <InputNumber
                      style={{ width: '100%' }}
                      min={1}
                      max={3660}
                      precision={0}
                      suffix="days"
                      disabled={windowLocked}
                    />
                  </Item>
                )}
                {windowKind === KpiWindowKind.PerPeriod && (
                  <Item
                    label="Read as a rolling average of"
                    name="rollingAverageOf"
                    rules={[{ type: 'number', min: 2, max: 12 }]}
                    extra="Leave blank to read the latest value. For values that add up per period, such as velocity over the last 7 sprints."
                  >
                    <InputNumber
                      style={{ width: '100%' }}
                      min={2}
                      max={12}
                      precision={0}
                      suffix="values"
                      placeholder="Latest value"
                    />
                  </Item>
                )}
              </>
            )
          }}
        </Item>
      </Form>
    </Modal>
  )
}

export default KpiForm
