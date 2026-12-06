'use client'

import { LabeledContent } from '@/src/components/common/content'
import PageActions from '@/src/components/common/page-actions'
import {
  createActionsColumn,
  WaydGrid,
} from '@/src/components/common/wayd-grid'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import { useMessage } from '@/src/components/contexts/messaging'
import {
  KpiCheckpointReadingDto,
  KpiMeasurementDto,
  KpiMeasurementSource,
  KpiRecalculation,
  KpiStatus,
  KpiTargetDirection,
} from '@/src/services/api/wayd.schemas'
import {
  KpiSubject,
  useCloseKpiMutation,
  useGetKpiQuery,
  useRecalculateKpiMutation,
  useRemoveKpiMeasurementMutation,
  useRemoveKpiMutation,
  useReopenKpiMutation,
  useResetKpiMeasurementMutation,
} from '@/src/store/features/common/kpis-api'
import { formatCalendarDate } from '@/src/utils/calendar-date'
import { apiErrorMessage, getDrawerWidthPixels } from '@/src/utils'
import { ExclamationCircleOutlined } from '@ant-design/icons'
import {
  Alert,
  Button,
  Drawer,
  Flex,
  Skeleton,
  Tag,
  Tooltip,
  Typography,
} from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import { useState } from 'react'
import {
  KpiHealthTag,
  KpiMeasurementSourceTag,
  KpiTrendTag,
  measurementSourceLabel,
} from '../kpi-status-tags'
import KpiBackfillForm from './kpi-backfill-form'
import KpiCheckpointPlanForm from './kpi-checkpoint-plan-form'
import KpiConfirmForm from './kpi-confirm-form'
import KpiCorrectionForm from './kpi-correction-form'
import KpiForm from './kpi-form'
import {
  atRiskLabel,
  describeAtRisk,
  describeChange,
  describeMeasurementTime,
  describeSchedule,
  describeTarget,
  describeWindow,
  formatKpiValue,
  formatPercent,
  kpiHeadline,
} from './kpi-format'
import KpiHistoryChart from './kpi-history-chart'
import KpiMeasurementForm from './kpi-measurement-form'
import KpiSourceForm from './kpi-source-form'
import KpiRecalculationChanges, {
  changesValue,
} from './kpi-recalculation-changes'

const { Text, Paragraph } = Typography

/** Room for a handful of rows, so one or two measurements still read as a list. */
const MEASUREMENTS_MIN_HEIGHT = 240

/** Room for a few checkpoints; a plan is usually a handful of quarters. */
const CHECKPOINTS_MIN_HEIGHT = 160

const STALE_EXPLANATION =
  'Its data changed after this value was computed, so recalculating it may give a different value.'

/**
 * A measurement's value; beneath a corrected one, what Wayd computed, and a
 * warning when the data behind a computed one changed after it was computed.
 */
const MeasurementValue = ({
  measurement,
  prefix,
  suffix,
}: {
  measurement: KpiMeasurementDto
  prefix?: string | null
  suffix?: string | null
}) => (
  <Flex vertical gap={0}>
    <Flex gap={6} align="center">
      {formatKpiValue(measurement.value, prefix, suffix)}
      {measurement.possiblyStale && (
        <Tooltip title={STALE_EXPLANATION}>
          <ExclamationCircleOutlined
            role="img"
            tabIndex={0}
            aria-label={`Possibly stale: ${STALE_EXPLANATION}`}
            style={{ color: 'var(--ant-color-warning)' }}
          />
        </Tooltip>
      )}
    </Flex>
    {measurement.source === KpiMeasurementSource.Corrected &&
      measurement.computedValue != null && (
        <Text type="secondary" style={{ fontSize: 12 }}>
          computed {formatKpiValue(measurement.computedValue, prefix, suffix)}
        </Text>
      )}
  </Flex>
)

/** What a recalculation that was applied did, for its success message. */
const describeRecalculated = (recalculation: KpiRecalculation) => {
  const changed = recalculation.changes.filter(changesValue).length
  if (changed === 0) return 'Recalculated. No value changed.'
  return `Recalculated. ${changed} ${changed === 1 ? 'value' : 'values'} changed.`
}

type DialogState =
  | { dialog: 'edit' }
  | { dialog: 'plan' }
  | { dialog: 'record' }
  | { dialog: 'correct'; measurement: KpiMeasurementDto }
  | { dialog: 'correct-computed'; measurement: KpiMeasurementDto }
  | { dialog: 'reset'; measurement: KpiMeasurementDto }
  | {
      dialog: 'confirm-recalculation'
      measurementId?: string
      recalculation: KpiRecalculation
    }
  | { dialog: 'backfill' }
  | { dialog: 'source' }
  | { dialog: 'remove-measurement'; measurement: KpiMeasurementDto }
  | { dialog: 'close' }
  | { dialog: 'reopen' }
  | { dialog: 'remove' }

export interface KpiDetailsDrawerProps {
  subject: KpiSubject
  kpiId: string
  onClose: () => void
}

/**
 * One KPI: what it is measured against, its history charted, and every
 * measurement, with the changes the viewer may make.
 */
const KpiDetailsDrawer = ({
  subject,
  kpiId,
  onClose,
}: KpiDetailsDrawerProps) => {
  const target = { ...subject, kpiId }
  const { data, isLoading, error, refetch } = useGetKpiQuery(target)
  const [dialog, setDialog] = useState<DialogState | null>(null)
  const closeDialog = () => setDialog(null)
  // Wider than most drawers, so the chart and the measurement grid have room.
  const [width] = useState(() =>
    Math.min(
      window.innerWidth,
      Math.max(640, Math.floor(getDrawerWidthPixels() * 1.4)),
    ),
  )

  const [closeKpi] = useCloseKpiMutation()
  const [reopenKpi] = useReopenKpiMutation()
  const [removeKpi] = useRemoveKpiMutation()
  const [removeMeasurement] = useRemoveKpiMeasurementMutation()
  const [resetMeasurement] = useResetKpiMeasurementMutation()
  const [recalculate, { isLoading: isRecalculating }] =
    useRecalculateKpiMutation()
  const messageApi = useMessage()

  const kpi = data?.kpi
  const isOpen = kpi?.status === KpiStatus.Active
  const canChange = !!data?.canManage
  const canChangeMeasurements = canChange && isOpen
  const isMetricSourced = !!kpi?.metric

  // Unconfirmed first: when a settled value would change, nothing is applied
  // and the viewer is shown the old and new values to confirm.
  const startRecalculation = async (measurementId?: string) => {
    // A second click while the first is answered would open a second dialog.
    if (isRecalculating) return
    try {
      const recalculation = await recalculate({
        ...target,
        measurementId,
        confirm: false,
      }).unwrap()
      if (recalculation.applied)
        messageApi.success(describeRecalculated(recalculation))
      else
        setDialog({
          dialog: 'confirm-recalculation',
          measurementId,
          recalculation,
        })
    } catch (error) {
      messageApi.error(
        apiErrorMessage(error, 'The values could not be recalculated.'),
      )
    }
  }

  const measurementActions = (m: KpiMeasurementDto) => {
    const remove = {
      key: 'remove',
      label: 'Remove',
      danger: true,
      onClick: () =>
        setDialog({ dialog: 'remove-measurement', measurement: m }),
    }
    // A computed value is never edited by hand, which the API refuses: it is
    // corrected, keeping what Wayd computed beside it.
    if (m.source === KpiMeasurementSource.Manual)
      return [
        {
          key: 'correct',
          label: 'Correct',
          onClick: () => setDialog({ dialog: 'correct', measurement: m }),
        },
        remove,
      ]
    if (m.source === KpiMeasurementSource.Corrected)
      return [
        {
          key: 'correct',
          label: 'Change Correction',
          onClick: () =>
            setDialog({ dialog: 'correct-computed', measurement: m }),
        },
        {
          key: 'reset',
          label: 'Reset to Computed',
          onClick: () => setDialog({ dialog: 'reset', measurement: m }),
        },
        remove,
      ]
    return [
      {
        key: 'correct',
        label: 'Correct',
        onClick: () =>
          setDialog({ dialog: 'correct-computed', measurement: m }),
      },
      ...(isMetricSourced
        ? [
            {
              key: 'recalculate',
              label: 'Recalculate',
              disabled: isRecalculating,
              onClick: () => startRecalculation(m.id),
            },
          ]
        : []),
      remove,
    ]
  }

  const columns: ColumnDef<KpiMeasurementDto, any>[] = [
    createActionsColumn<KpiMeasurementDto>({
      unavailable: !canChangeMeasurements,
      ariaLabel: 'Measurement actions',
      getItems: measurementActions,
    }),
    {
      id: 'period',
      header: 'When',
      size: 210,
      accessorFn: (m) => m.measuredAt ?? m.periodEnd,
      cell: ({ row }) =>
        kpi ? describeMeasurementTime(row.original, kpi.window) : '',
    },
    {
      id: 'value',
      header: 'Value',
      size: 140,
      accessorKey: 'value',
      cell: ({ row }) => (
        <MeasurementValue
          measurement={row.original}
          prefix={kpi?.prefix}
          suffix={kpi?.suffix}
        />
      ),
    },
    {
      id: 'source',
      header: 'Source',
      size: 120,
      accessorFn: measurementSourceLabel,
      cell: ({ row }) => <KpiMeasurementSourceTag measurement={row.original} />,
    },
    { id: 'sampleSize', header: 'Sample', size: 90, accessorKey: 'sampleSize' },
    {
      id: 'measuredBy',
      header: 'Measured By',
      size: 170,
      accessorFn: (m) => m.measuredBy?.name ?? '',
    },
    { id: 'note', header: 'Note', size: 240, accessorKey: 'note' },
  ]

  const checkpointColumns: ColumnDef<KpiCheckpointReadingDto, any>[] = [
    {
      id: 'date',
      header: 'Due',
      size: 120,
      accessorFn: (r) => r.checkpoint.date,
      cell: ({ row }) => formatCalendarDate(row.original.checkpoint.date),
    },
    {
      id: 'label',
      header: 'Checkpoint',
      size: 110,
      accessorFn: (r) => r.checkpoint.label,
    },
    {
      id: 'planned',
      header: 'Planned',
      size: 100,
      accessorFn: (r) => r.checkpoint.plannedValue,
      cell: ({ row }) =>
        formatKpiValue(
          row.original.checkpoint.plannedValue,
          kpi?.prefix,
          kpi?.suffix,
        ),
    },
    {
      id: 'atRisk',
      header: 'At Risk',
      size: 100,
      accessorFn: (r) => r.checkpoint.atRiskValue,
      cell: ({ row }) =>
        row.original.checkpoint.atRiskValue == null
          ? '—'
          : formatKpiValue(
              row.original.checkpoint.atRiskValue,
              kpi?.prefix,
              kpi?.suffix,
            ),
    },
    // Health before the measurement, which is wide: whether each checkpoint
    // was met is what the table is for, so it must not need a scroll.
    {
      id: 'health',
      header: 'Health',
      size: 120,
      // A checkpoint with nothing read against it sorts after the rest, whatever its reading carries.
      accessorFn: (r) => (r.measurement ? r.reading.health : undefined),
      sortUndefined: 'last',
      cell: ({ row }) =>
        row.original.measurement ? (
          <KpiHealthTag health={row.original.reading.health} />
        ) : (
          'Not measured'
        ),
    },
    {
      id: 'actual',
      header: 'Read Against It',
      size: 240,
      accessorFn: (r) => (r.measurement ? r.reading.value : undefined),
      sortUndefined: 'last',
      cell: ({ row }) =>
        row.original.measurement && kpi
          ? `${formatKpiValue(row.original.reading.value, kpi.prefix, kpi.suffix)} · ${describeMeasurementTime(row.original.measurement, kpi.window)}`
          : '—',
    },
  ]

  const actionItems: ItemType[] = !canChange
    ? []
    : [
        {
          key: 'edit',
          label: 'Edit',
          onClick: () => setDialog({ dialog: 'edit' }),
        },
        ...(isOpen
          ? [
              {
                key: 'plan',
                label: 'Checkpoint Plan',
                onClick: () => setDialog({ dialog: 'plan' }),
              },
              {
                key: 'source',
                label: 'Change Source',
                onClick: () => setDialog({ dialog: 'source' }),
              },
            ]
          : []),
        ...(isOpen && isMetricSourced
          ? [
              {
                key: 'recalculate',
                label: 'Recalculate All',
                disabled: isRecalculating,
                onClick: () => startRecalculation(),
              },
              {
                key: 'backfill',
                label: 'Backfill History',
                onClick: () => setDialog({ dialog: 'backfill' }),
              },
            ]
          : []),
        isOpen
          ? {
              key: 'close',
              label: 'Close',
              onClick: () => setDialog({ dialog: 'close' }),
            }
          : {
              key: 'reopen',
              label: 'Reopen',
              onClick: () => setDialog({ dialog: 'reopen' }),
            },
        { type: 'divider' },
        {
          key: 'remove',
          label: 'Remove',
          danger: true,
          onClick: () => setDialog({ dialog: 'remove' }),
        },
      ]

  const headline = kpi ? kpiHeadline(kpi) : undefined
  const atRisk = kpi ? describeAtRisk(kpi.goal, kpi.prefix, kpi.suffix) : null

  return (
    <Drawer
      title={kpi ? `${kpi.key} · ${kpi.name}` : 'KPI'}
      open
      onClose={onClose}
      size={width}
      destroyOnHidden
      extra={
        canChange && kpi ? (
          <Flex gap={8}>
            {canChangeMeasurements && (
              <Button
                type="primary"
                onClick={() => setDialog({ dialog: 'record' })}
              >
                Record Measurement
              </Button>
            )}
            <PageActions actionItems={actionItems} />
          </Flex>
        ) : undefined
      }
    >
      {isLoading ? (
        <Skeleton active />
      ) : error || !kpi || !data ? (
        <Alert
          type="error"
          showIcon
          title="The KPI could not be loaded. It may have been removed."
          action={
            <Button size="small" onClick={refetch}>
              Retry
            </Button>
          }
        />
      ) : (
        <Flex vertical gap={16}>
          <Flex gap={8} wrap align="center">
            {kpi.status === KpiStatus.Closed && <Tag>Closed</Tag>}
            {kpi.category && <Tag>{kpi.category.name}</Tag>}
            <KpiHealthTag health={kpi.reading.health} />
            <KpiTrendTag trend={kpi.reading.trend} />
          </Flex>
          {kpi.description && (
            <Paragraph style={{ marginBottom: 0 }}>{kpi.description}</Paragraph>
          )}

          <Flex gap={24} wrap>
            <LabeledContent label={headline!.label}>
              <Text strong style={{ fontSize: 18 }}>
                {headline!.text}
              </Text>
            </LabeledContent>
            {kpi.reading.averagedCount != null && (
              <LabeledContent label="Latest">
                {formatKpiValue(
                  kpi.reading.latestValue,
                  kpi.prefix,
                  kpi.suffix,
                )}
              </LabeledContent>
            )}
            <LabeledContent label="Source">
              {kpi.metric ? (
                <>
                  {kpi.metric.metricName}
                  <Text type="secondary">
                    {' '}
                    ({describeSchedule(kpi.metric)})
                  </Text>
                </>
              ) : (
                'Entered by hand'
              )}
            </LabeledContent>
            <LabeledContent label="Each value covers">
              {describeWindow(kpi.window)}
              {kpi.rollingAverageOf != null && (
                <Text type="secondary">
                  {' '}
                  (read as the average of the last {kpi.rollingAverageOf})
                </Text>
              )}
            </LabeledContent>
            <LabeledContent label="Direction">
              {kpi.goal.direction === KpiTargetDirection.Increase
                ? 'Higher is better'
                : 'Lower is better'}
            </LabeledContent>
            <LabeledContent label="Baseline">
              {formatKpiValue(kpi.goal.baselineValue, kpi.prefix, kpi.suffix)}
              {kpi.goal.baselineWindowStart && kpi.goal.baselineWindowEnd && (
                <Text type="secondary">
                  {' '}
                  ({formatCalendarDate(kpi.goal.baselineWindowStart)} –{' '}
                  {formatCalendarDate(kpi.goal.baselineWindowEnd)})
                </Text>
              )}
            </LabeledContent>
            <LabeledContent label="Target">
              {describeTarget(kpi.goal, kpi.prefix, kpi.suffix)}
            </LabeledContent>
            {atRisk && (
              <LabeledContent label={atRiskLabel(kpi.goal.direction)}>
                {atRisk}
              </LabeledContent>
            )}
            {kpi.reading.checkpoint && (
              <LabeledContent label="Judged against">
                {kpi.reading.checkpoint.label} plan:{' '}
                {formatKpiValue(
                  kpi.reading.checkpoint.plannedValue,
                  kpi.prefix,
                  kpi.suffix,
                )}
              </LabeledContent>
            )}
            <LabeledContent label="Change from baseline">
              {kpi.reading.changeFromBaseline == null
                ? '—'
                : describeChange(
                    kpi.reading.changeFromBaseline,
                    kpi.reading.changeFromBaselinePercent,
                    kpi.prefix,
                    kpi.suffix,
                  )}
            </LabeledContent>
            <LabeledContent label="Progress to target">
              {kpi.reading.progressToTarget == null
                ? '—'
                : formatPercent(kpi.reading.progressToTarget * 100)}
            </LabeledContent>
          </Flex>

          <KpiHistoryChart
            values={data.measurements.map((m) => ({
              periodStart: m.periodStart,
              periodEnd: m.periodEnd,
              value: m.value,
              measuredAt: m.measuredAt,
            }))}
            goal={kpi.goal}
            checkpoints={kpi.checkpoints}
            prefix={kpi.prefix ?? undefined}
            suffix={kpi.suffix ?? undefined}
            isLoading={false}
          />

          {data.checkpointReadings.length > 0 && (
            <div>
              <Text strong style={{ fontSize: 14 }}>
                Checkpoint Plan
              </Text>
              <WaydGrid
                variant="simple"
                columns={checkpointColumns}
                data={data.checkpointReadings}
                getRowId={(r) => r.checkpoint.date}
                minHeight={CHECKPOINTS_MIN_HEIGHT}
              />
            </div>
          )}

          <div>
            <Text strong style={{ fontSize: 14 }}>
              Measurements
            </Text>
            <WaydGrid
              variant="simple"
              columns={columns}
              data={data.measurements}
              getRowId={(m) => m.id}
              emptyMessage="No measurements yet"
              minHeight={MEASUREMENTS_MIN_HEIGHT}
            />
          </div>
        </Flex>
      )}

      {kpi && dialog?.dialog === 'edit' && (
        <KpiForm
          subject={subject}
          kpi={kpi}
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        />
      )}
      {kpi && dialog?.dialog === 'plan' && (
        <KpiCheckpointPlanForm
          target={target}
          checkpoints={kpi.checkpoints}
          direction={kpi.goal.direction}
          prefix={kpi.prefix ?? undefined}
          suffix={kpi.suffix ?? undefined}
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        />
      )}
      {kpi && dialog?.dialog === 'record' && (
        <KpiMeasurementForm
          target={target}
          measurementWindow={kpi.window}
          prefix={kpi.prefix ?? undefined}
          suffix={kpi.suffix ?? undefined}
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        />
      )}
      {kpi && dialog?.dialog === 'correct' && (
        <KpiMeasurementForm
          target={target}
          measurementWindow={kpi.window}
          prefix={kpi.prefix ?? undefined}
          suffix={kpi.suffix ?? undefined}
          measurement={dialog.measurement}
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        />
      )}
      {kpi && dialog?.dialog === 'correct-computed' && (
        <KpiCorrectionForm
          target={target}
          measurementWindow={kpi.window}
          measurement={dialog.measurement}
          prefix={kpi.prefix ?? undefined}
          suffix={kpi.suffix ?? undefined}
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        />
      )}
      {kpi && dialog?.dialog === 'reset' && (
        <KpiConfirmForm
          title="Reset to the computed value?"
          okText="Reset"
          onConfirm={() =>
            resetMeasurement({
              ...target,
              measurementId: dialog.measurement.id,
            }).unwrap()
          }
          successMessage="Measurement reset to the computed value."
          failureMessage="The measurement could not be reset."
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        >
          {describeMeasurementTime(dialog.measurement, kpi.window)}: the
          corrected{' '}
          {formatKpiValue(dialog.measurement.value, kpi.prefix, kpi.suffix)} is
          replaced by the{' '}
          {formatKpiValue(
            dialog.measurement.computedValue,
            kpi.prefix,
            kpi.suffix,
          )}{' '}
          Wayd computed, and recalculating may change it again.
        </KpiConfirmForm>
      )}
      {kpi && dialog?.dialog === 'confirm-recalculation' && (
        <KpiConfirmForm
          title="Replace settled values?"
          okText="Replace"
          onConfirm={() =>
            recalculate({
              ...target,
              measurementId: dialog.measurementId,
              confirm: true,
            }).unwrap()
          }
          successMessage="Recalculated."
          failureMessage="The values could not be recalculated."
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
          width={640}
        >
          <KpiRecalculationChanges
            recalculation={dialog.recalculation}
            measurementWindow={kpi.window}
            prefix={kpi.prefix}
            suffix={kpi.suffix}
          />
        </KpiConfirmForm>
      )}
      {kpi && dialog?.dialog === 'source' && (
        <KpiSourceForm
          subject={subject}
          kpi={kpi}
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        />
      )}
      {kpi?.metric && dialog?.dialog === 'backfill' && (
        <KpiBackfillForm
          target={target}
          measurementWindow={kpi.window}
          metric={kpi.metric}
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        />
      )}
      {kpi && dialog?.dialog === 'remove-measurement' && (
        <KpiConfirmForm
          title="Remove this measurement?"
          okText="Remove"
          danger
          onConfirm={() =>
            removeMeasurement({
              ...target,
              measurementId: dialog.measurement.id,
            }).unwrap()
          }
          successMessage="Measurement removed."
          failureMessage="The measurement could not be removed."
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        >
          {formatKpiValue(dialog.measurement.value, kpi.prefix, kpi.suffix)},{' '}
          {describeMeasurementTime(dialog.measurement, kpi.window)}
        </KpiConfirmForm>
      )}
      {kpi && dialog?.dialog === 'close' && (
        <KpiConfirmForm
          title="Close this KPI?"
          okText="Close KPI"
          onConfirm={() => closeKpi(target).unwrap()}
          successMessage="KPI closed."
          failureMessage="The KPI could not be closed."
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        >
          It leaves the scorecard and keeps its measurements as history. Reopen
          it to measure it again.
        </KpiConfirmForm>
      )}
      {kpi && dialog?.dialog === 'reopen' && (
        <KpiConfirmForm
          title="Reopen this KPI?"
          okText="Reopen"
          onConfirm={() => reopenKpi(target).unwrap()}
          successMessage="KPI reopened."
          failureMessage="The KPI could not be reopened."
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        >
          It returns to the scorecard and takes measurements again.
        </KpiConfirmForm>
      )}
      {kpi && dialog?.dialog === 'remove' && (
        <KpiConfirmForm
          title="Remove this KPI for good?"
          okText="Remove"
          danger
          onConfirm={async () => {
            await removeKpi(target).unwrap()
            onClose()
          }}
          successMessage="KPI removed."
          failureMessage="The KPI could not be removed."
          onFormComplete={closeDialog}
          onFormCancel={closeDialog}
        >
          {kpi.name} and its {data?.measurements.length ?? 0} measurement(s) are
          deleted. Close it instead to keep its history.
        </KpiConfirmForm>
      )}
    </Drawer>
  )
}

export default KpiDetailsDrawer
