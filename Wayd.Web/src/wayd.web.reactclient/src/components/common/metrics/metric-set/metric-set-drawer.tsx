'use client'

import {
  HolderOutlined,
  MinusCircleOutlined,
  PlusCircleOutlined,
} from '@ant-design/icons'
import {
  closestCenter,
  DndContext,
  DragEndEvent,
  KeyboardSensor,
  PointerSensor,
  useSensor,
  useSensors,
} from '@dnd-kit/core'
import {
  arrayMove,
  SortableContext,
  sortableKeyboardCoordinates,
  useSortable,
  verticalListSortingStrategy,
} from '@dnd-kit/sortable'
import { CSS } from '@dnd-kit/utilities'
import {
  Button,
  Drawer,
  Flex,
  Grid,
  InputNumber,
  Popconfirm,
  Select,
  Switch,
  Tag,
  Typography,
} from 'antd'
import { FC, useState } from 'react'
import { useMessage } from '@/src/components/contexts/messaging'
import { caseInsensitiveCompare } from '@/src/components/common/wayd-grid'
import {
  KpiOutlierMethod,
  KpiSampleStatistic,
  KpiSamplingDto,
  MetricSetDto,
  MetricWindowDto,
  MetricWindowSettingDto,
  MetricWindowUnit,
} from '@/src/services/api/wayd.schemas'
import {
  MetricSubject,
  useResetMetricSetMutation,
  useSaveMetricSetMutation,
} from '@/src/store/features/common/metrics-api'
import { formErrorFeedback } from '@/src/utils'
import { PeriodNoun, samplingText, windowText } from './metric-readings'
import styles from './metric-set-drawer.module.css'

const { Text } = Typography
const { useBreakpoint } = Grid

/** One metric of the set being edited; a null window or sampling follows the metric's default. */
export interface MetricChoice {
  code: string
  showOnHome: boolean
  window: MetricWindowDto | null
  sampling: KpiSamplingDto | null
}

/** What the drawer knows of a metric, from the set or from the metrics it could add. */
interface MetricInfo {
  code: string
  name: string
  description: string
  applies: boolean
  windowSetting?: MetricWindowSettingDto | null
  defaultSampling?: KpiSamplingDto | null
}

/** The choices the saved set holds, with each default left as null. */
export const choicesOf = (set: MetricSetDto): MetricChoice[] =>
  set.metrics.map((m) => ({
    code: m.code,
    showOnHome: m.showOnHome,
    window: m.windowIsDefault ? null : (m.window ?? null),
    sampling: m.samplingIsDefault ? null : (m.sampling ?? null),
  }))

const sameSampling = (a: KpiSamplingDto | null, b: KpiSamplingDto | null) =>
  a === b ||
  (!!a &&
    !!b &&
    a.statistic === b.statistic &&
    a.percentile === b.percentile &&
    a.outlierMethod === b.outlierMethod)

/** Whether two lists of choices would save the same set. */
export const sameChoices = (a: MetricChoice[], b: MetricChoice[]) =>
  a.length === b.length &&
  a.every(
    (c, i) =>
      c.code === b[i].code &&
      c.showOnHome === b[i].showOnHome &&
      c.window?.length === b[i].window?.length &&
      sameSampling(c.sampling, b[i].sampling),
  )

/** The request the API takes for the choices: a default is left out. */
export const toSaveRequest = (choices: MetricChoice[]) => ({
  metrics: choices.map((c) => ({
    code: c.code,
    showOnHome: c.showOnHome,
    window: c.window ? { length: c.window.length, unit: c.window.unit } : null,
    sampling: c.sampling
      ? {
          statistic: c.sampling.statistic,
          percentile: c.sampling.percentile,
          outlierMethod: c.sampling.outlierMethod,
        }
      : null,
  })),
})

/**
 * The choice with a window or sampling equal to the metric's default stored as
 * the default, so it goes on following the default when that changes rather
 * than pinning today's value.
 */
export const followingDefaults = (
  choice: MetricChoice,
  info: Pick<MetricInfo, 'windowSetting' | 'defaultSampling'>,
): MetricChoice => ({
  ...choice,
  window:
    choice.window?.length === info.windowSetting?.defaultLength
      ? null
      : choice.window,
  sampling: sameSampling(choice.sampling, info.defaultSampling ?? null)
    ? null
    : choice.sampling,
})

const windowUnitText = (
  setting: MetricWindowSettingDto,
  periodNoun: PeriodNoun,
) => (setting.unit === MetricWindowUnit.Days ? 'days' : periodNoun)

interface ChoiceRowProps {
  choice: MetricChoice
  info: MetricInfo
  periodNoun: PeriodNoun
  canRemove: boolean
  onChange: (choice: MetricChoice) => void
  onRemove: () => void
}

const ChoiceRow: FC<ChoiceRowProps> = ({
  choice,
  info,
  periodNoun,
  canRemove,
  onChange,
  onRemove,
}) => {
  const {
    attributes,
    listeners,
    setNodeRef,
    setActivatorNodeRef,
    transform,
    transition,
    isDragging,
  } = useSortable({ id: choice.code })

  const setting = info.windowSetting
  const sampling = choice.sampling ?? info.defaultSampling ?? null

  return (
    <li
      ref={setNodeRef}
      // dnd-kit positions the row while it moves; nothing else is inline.
      style={{ transform: CSS.Translate.toString(transform), transition }}
      className={`${styles.item} ${isDragging ? styles.dragging : ''}`}
    >
      <div className={styles.row}>
        <Button
          ref={setActivatorNodeRef}
          type="text"
          size="small"
          icon={<HolderOutlined />}
          className={styles.handle}
          {...attributes}
          {...listeners}
          aria-label={`Drag ${info.name}`}
        />
        <div className={styles.text}>
          <span className={styles.title}>
            <Text>{info.name}</Text>
            {!info.applies && <Tag>No longer applies</Tag>}
          </span>
          <Text type="secondary" className={styles.description}>
            {info.description}
          </Text>
        </div>
        <Button
          type="text"
          size="small"
          icon={<MinusCircleOutlined />}
          disabled={!canRemove}
          onClick={onRemove}
          aria-label={`Remove ${info.name}`}
        />
      </div>
      <Flex vertical gap={8} className={styles.settings}>
        <Flex gap={8} align="center">
          <Switch
            size="small"
            checked={choice.showOnHome}
            onChange={(showOnHome) => onChange({ ...choice, showOnHome })}
            aria-label={`Show ${info.name} on the home page`}
          />
          <Text>Show on the home page</Text>
        </Flex>
        {setting && (
          <Flex gap={8} align="center" wrap>
            <Text>Window</Text>
            <InputNumber
              size="small"
              min={setting.minLength}
              max={setting.maxLength}
              precision={0}
              value={choice.window?.length ?? null}
              placeholder={String(setting.defaultLength)}
              onChange={(length) =>
                onChange({
                  ...choice,
                  window:
                    length == null
                      ? null
                      : { length: Number(length), unit: setting.unit },
                })
              }
              suffix={windowUnitText(setting, periodNoun)}
              aria-label={`${info.name} window`}
              style={{ width: 130 }}
            />
            <Text type="secondary" style={{ fontSize: 12 }}>
              {choice.window
                ? `${setting.minLength}–${setting.maxLength}`
                : `Default: ${windowText({ length: setting.defaultLength, unit: setting.unit }, periodNoun).toLowerCase()}${setting.followsSprintWindow ? ', the organization’s sprint window' : ''}`}
            </Text>
          </Flex>
        )}
        {sampling && (
          <Flex gap={8} align="center" wrap>
            <Select
              size="small"
              value={sampling.statistic}
              onChange={(statistic) =>
                onChange({ ...choice, sampling: { ...sampling, statistic } })
              }
              options={[
                { value: KpiSampleStatistic.Average, label: 'Average' },
                { value: KpiSampleStatistic.Median, label: 'Median' },
              ]}
              aria-label={`${info.name} statistic`}
              style={{ width: 110 }}
            />
            <InputNumber
              size="small"
              min={1}
              max={100}
              precision={0}
              value={sampling.percentile}
              onChange={(percentile) =>
                percentile != null &&
                onChange({
                  ...choice,
                  sampling: { ...sampling, percentile: Number(percentile) },
                })
              }
              suffix="%"
              aria-label={`${info.name} percentile of items kept`}
              style={{ width: 90 }}
            />
            <Select
              size="small"
              value={sampling.outlierMethod}
              disabled={sampling.percentile >= 100}
              onChange={(outlierMethod) =>
                onChange({
                  ...choice,
                  sampling: { ...sampling, outlierMethod },
                })
              }
              options={[
                { value: KpiOutlierMethod.Balanced, label: 'Balanced' },
                { value: KpiOutlierMethod.Forecasting, label: 'Forecasting' },
              ]}
              aria-label={`${info.name} outlier method`}
              style={{ width: 130 }}
            />
            {choice.sampling ? (
              <Button
                size="small"
                type="link"
                onClick={() => onChange({ ...choice, sampling: null })}
              >
                Use default
              </Button>
            ) : (
              <Text type="secondary" style={{ fontSize: 12 }}>
                {`Default: ${samplingText(info.defaultSampling)?.toLowerCase()}`}
              </Text>
            )}
          </Flex>
        )}
      </Flex>
    </li>
  )
}

export interface MetricSetDrawerProps {
  subject: MetricSubject
  set: MetricSetDto
  /** What a metric's window counts on this record, by the metric's code. */
  periodNounFor: (code: string) => PeriodNoun
  onClose: () => void
}

/**
 * Chooses a record's metrics: adds and removes them, orders them by dragging,
 * and sets how each is read. Saves the whole set at once, which keeps it from
 * then on, and offers to return a record that saved a set to its default.
 */
const MetricSetDrawer: FC<MetricSetDrawerProps> = ({
  subject,
  set,
  periodNounFor,
  onClose,
}) => {
  const screens = useBreakpoint()
  const messageApi = useMessage()
  const [saveMetricSet, { isLoading: isSaving }] = useSaveMetricSetMutation()
  const [resetMetricSet, { isLoading: isResetting }] =
    useResetMetricSetMutation()
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 4 } }),
    useSensor(KeyboardSensor, {
      coordinateGetter: sortableKeyboardCoordinates,
    }),
  )

  const [choices, setChoices] = useState(() => choicesOf(set))
  const [dragging, setDragging] = useState(false)

  const infos = new Map<string, MetricInfo>([
    ...set.metrics.map((m) => [m.code, { ...m }] as const),
    ...set.available.map((m) => [m.code, { ...m, applies: true }] as const),
  ])
  const nameOf = (id: string | number) => infos.get(String(id))?.name ?? id
  const chosen = new Set(choices.map((c) => c.code))
  const addable = [...infos.values()]
    .filter((m) => !chosen.has(m.code) && m.applies)
    .sort((a, b) => caseInsensitiveCompare(a.name, b.name))
  const isDirty = !sameChoices(choices, choicesOf(set))
  // A set on the default can be saved unchanged, to keep it as the record's own.
  const canSave = (isDirty || set.isDefault) && choices.length > 0

  const handleDragEnd = ({ active, over }: DragEndEvent) => {
    setDragging(false)
    if (!over || active.id === over.id) return
    const codes = choices.map((c) => c.code)
    setChoices(
      arrayMove(
        choices,
        codes.indexOf(String(active.id)),
        codes.indexOf(String(over.id)),
      ),
    )
  }

  const save = async () => {
    try {
      await saveMetricSet({
        ...subject,
        request: toSaveRequest(choices),
      }).unwrap()
      messageApi.success(`${set.name}'s metrics saved.`)
      onClose()
    } catch (error) {
      messageApi.error(
        formErrorFeedback(
          error,
          `An error occurred while saving ${set.name}'s metrics.`,
          { fieldNames: [] },
        ).message,
      )
    }
  }

  const reset = async () => {
    try {
      await resetMetricSet(subject).unwrap()
      messageApi.success(`${set.name} follows its default metrics again.`)
      onClose()
    } catch (error) {
      messageApi.error(
        formErrorFeedback(
          error,
          `An error occurred while returning ${set.name} to its default metrics.`,
          { fieldNames: [] },
        ).message,
      )
    }
  }

  return (
    <Drawer
      title="Configure metrics"
      open
      onClose={onClose}
      size={screens.sm ? 480 : '100%'}
      destroyOnHidden
      // Escape cancels a keyboard drag; it must not also close the drawer.
      keyboard={!dragging}
      footer={
        <Flex justify="space-between" gap="small" wrap>
          {set.isDefault ? (
            <span />
          ) : (
            <Popconfirm
              title="Return to the default metrics?"
              description={`${set.name} shows its organization's default set for its methodology again, and follows it as it changes.`}
              okText="Return to default"
              onConfirm={reset}
            >
              <Button loading={isResetting}>Return to default</Button>
            </Popconfirm>
          )}
          <Flex gap="small">
            <Button onClick={onClose}>Cancel</Button>
            <Button
              type="primary"
              onClick={save}
              loading={isSaving}
              disabled={!canSave}
            >
              Save
            </Button>
          </Flex>
        </Flex>
      }
    >
      <Flex vertical gap="middle">
        <Text type="secondary">
          {set.isDefault
            ? `${set.name} shows its organization's default metrics for its methodology. Saving keeps your set from then on, even if the default changes.`
            : `${set.name} shows a set of its own.`}{' '}
          Leave a window blank to use the metric&apos;s default.
        </Text>
        <DndContext
          sensors={sensors}
          collisionDetection={closestCenter}
          onDragStart={() => setDragging(true)}
          onDragCancel={() => setDragging(false)}
          onDragEnd={handleDragEnd}
          // The defaults announce each row by its id, a metric code.
          accessibility={{
            announcements: {
              onDragStart: ({ active }) => `Picked up ${nameOf(active.id)}.`,
              onDragOver: ({ active, over }) =>
                over
                  ? `${nameOf(active.id)} is over ${nameOf(over.id)}.`
                  : `${nameOf(active.id)} is no longer over a metric.`,
              onDragEnd: ({ active, over }) =>
                over
                  ? `${nameOf(active.id)} was dropped at ${nameOf(over.id)}'s place.`
                  : `${nameOf(active.id)} was dropped.`,
              onDragCancel: ({ active }) =>
                `Moving ${nameOf(active.id)} was cancelled.`,
            },
          }}
        >
          <SortableContext
            items={choices.map((c) => c.code)}
            strategy={verticalListSortingStrategy}
          >
            <ol className={styles.list} aria-label="Chosen metrics">
              {choices.map((choice, index) => {
                const info = infos.get(choice.code)
                if (!info) return null
                return (
                  <ChoiceRow
                    key={choice.code}
                    choice={choice}
                    info={info}
                    periodNoun={periodNounFor(choice.code)}
                    canRemove={choices.length > 1}
                    onChange={(next) =>
                      setChoices(
                        choices.map((c, i) =>
                          i === index ? followingDefaults(next, info) : c,
                        ),
                      )
                    }
                    onRemove={() =>
                      setChoices(choices.filter((c) => c.code !== choice.code))
                    }
                  />
                )
              })}
            </ol>
          </SortableContext>
        </DndContext>
        {addable.length > 0 && (
          <Flex vertical gap={8}>
            <Text strong>Add a metric</Text>
            <ul className={styles.list} aria-label="Metrics to add">
              {addable.map((metric) => (
                <li key={metric.code} className={styles.item}>
                  <div className={styles.row}>
                    <div className={styles.text}>
                      <Text>{metric.name}</Text>
                      <Text type="secondary" className={styles.description}>
                        {metric.description}
                      </Text>
                    </div>
                    <Button
                      type="text"
                      size="small"
                      icon={<PlusCircleOutlined />}
                      onClick={() =>
                        setChoices([
                          ...choices,
                          {
                            code: metric.code,
                            showOnHome: true,
                            window: null,
                            sampling: null,
                          },
                        ])
                      }
                      aria-label={`Add ${metric.name}`}
                    />
                  </div>
                </li>
              ))}
            </ul>
          </Flex>
        )}
      </Flex>
    </Drawer>
  )
}

export default MetricSetDrawer
