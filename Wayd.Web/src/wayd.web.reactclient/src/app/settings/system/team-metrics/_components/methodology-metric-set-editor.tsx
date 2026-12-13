'use client'

import {
  ArrowDownOutlined,
  ArrowUpOutlined,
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
import { Button, Flex, Popconfirm, Tag, Typography } from 'antd'
import { FC, ReactNode, useState } from 'react'
import { useMessage } from '@/src/components/contexts/messaging'
import { caseInsensitiveCompare } from '@/src/components/common/wayd-grid'
import { formErrorFeedback } from '@/src/utils'
import {
  MethodologyMetricDefaultsDto,
  TeamMetricDefaultsMetricDto,
} from '@/src/services/api/wayd.schemas'
import {
  useResetTeamMetricDefaultsMutation,
  useSetTeamMetricDefaultsMutation,
} from '@/src/store/features/admin/system-settings-api'
import styles from './methodology-metric-set-editor.module.css'

const { Text } = Typography

/** The codes of the metrics in the set, in order. */
const chosenCodes = (set: MethodologyMetricDefaultsDto) =>
  set.metrics
    .filter((m) => m.position != null)
    .sort((a, b) => (a.position ?? 0) - (b.position ?? 0))
    .map((m) => m.code)

const sameOrder = (a: string[], b: string[]) =>
  a.length === b.length && a.every((code, i) => code === b[i])

interface MetricTextProps {
  metric: TeamMetricDefaultsMetricDto
  methodology: string
}

const MetricText: FC<MetricTextProps> = ({ metric, methodology }) => (
  <div className={styles.text}>
    <span className={styles.title}>
      <Text>{metric.name}</Text>
      {metric.requiresCadence && (
        <Tag>{`${methodology} teams with a reporting cadence`}</Tag>
      )}
    </span>
    <Text type="secondary" className={styles.description}>
      {metric.description}
    </Text>
  </div>
)

interface ChosenRowProps {
  metric: TeamMetricDefaultsMetricDto
  methodology: string
  position: number
  canUpdate: boolean
  isFirst: boolean
  isLast: boolean
  canRemove: boolean
  onMove: (offset: -1 | 1) => void
  onRemove: () => void
}

const ChosenRow: FC<ChosenRowProps> = ({
  metric,
  methodology,
  position,
  canUpdate,
  isFirst,
  isLast,
  canRemove,
  onMove,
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
  } = useSortable({ id: metric.code, disabled: !canUpdate })

  return (
    <li
      ref={setNodeRef}
      // dnd-kit positions the row while it moves; nothing else is inline.
      style={{ transform: CSS.Translate.toString(transform), transition }}
      className={`${styles.item} ${isDragging ? styles.dragging : ''}`}
    >
      <div className={styles.row}>
        {canUpdate && (
          <Button
            ref={setActivatorNodeRef}
            type="text"
            size="small"
            icon={<HolderOutlined />}
            className={styles.handle}
            {...attributes}
            {...listeners}
            aria-label={`Drag ${metric.name}`}
          />
        )}
        <span className={styles.position}>{position}</span>
        <MetricText metric={metric} methodology={methodology} />
        {canUpdate && (
          <>
            <Button
              type="text"
              size="small"
              icon={<ArrowUpOutlined />}
              disabled={isFirst}
              onClick={() => onMove(-1)}
              aria-label={`Move ${metric.name} up`}
            />
            <Button
              type="text"
              size="small"
              icon={<ArrowDownOutlined />}
              disabled={isLast}
              onClick={() => onMove(1)}
              aria-label={`Move ${metric.name} down`}
            />
            <Button
              type="text"
              size="small"
              icon={<MinusCircleOutlined />}
              disabled={!canRemove}
              title={
                canRemove
                  ? undefined
                  : 'A default set holds at least one metric.'
              }
              onClick={onRemove}
              aria-label={`Remove ${metric.name}`}
            />
          </>
        )}
      </div>
    </li>
  )
}

interface SectionProps {
  title: string
  hint: string
  children: ReactNode
}

const Section: FC<SectionProps> = ({ title, hint, children }) => (
  <Flex vertical gap={8}>
    <div>
      <Text strong>{title}</Text>
      <br />
      <Text type="secondary" className={styles.description}>
        {hint}
      </Text>
    </div>
    {children}
  </Flex>
)

export interface MethodologyMetricSetEditorProps {
  set: MethodologyMetricDefaultsDto
  canUpdate: boolean
}

/**
 * One methodology's default team metric set: the metrics in it, reordered by
 * dragging or by their arrows, and the metrics that apply but are left out,
 * any of which can be added. Saves the whole set at once, and offers to return
 * a set the organization has chosen to the one Wayd ships.
 */
const MethodologyMetricSetEditor: FC<MethodologyMetricSetEditorProps> = ({
  set,
  canUpdate,
}) => {
  const messageApi = useMessage()
  const [setTeamMetricDefaults, { isLoading: isSaving }] =
    useSetTeamMetricDefaultsMutation()
  const [resetTeamMetricDefaults, { isLoading: isResetting }] =
    useResetTeamMetricDefaultsMutation()
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 4 } }),
    useSensor(KeyboardSensor, {
      coordinateGetter: sortableKeyboardCoordinates,
    }),
  )

  const [chosen, setChosen] = useState(() => chosenCodes(set))
  // A fresh copy of the set replaces the edits, so nothing is left unsaved.
  const [loadedSet, setLoadedSet] = useState(set)
  if (set !== loadedSet) {
    setLoadedSet(set)
    setChosen(chosenCodes(set))
  }

  const byCode = new Map(set.metrics.map((m) => [m.code, m]))
  const leftOut = set.metrics
    .filter((m) => !chosen.includes(m.code))
    .sort((a, b) => caseInsensitiveCompare(a.name, b.name))
  const isDirty = !sameOrder(chosen, chosenCodes(set))

  const move = (index: number, offset: -1 | 1) =>
    setChosen(arrayMove(chosen, index, index + offset))

  const handleDragEnd = ({ active, over }: DragEndEvent) => {
    if (!over || active.id === over.id) return
    setChosen(
      arrayMove(
        chosen,
        chosen.indexOf(String(active.id)),
        chosen.indexOf(String(over.id)),
      ),
    )
  }

  const save = async () => {
    try {
      await setTeamMetricDefaults({
        methodology: set.methodology,
        request: { metrics: chosen },
      }).unwrap()
      messageApi.success(`${set.methodology} default metric set saved.`)
    } catch (error) {
      messageApi.error(
        formErrorFeedback(
          error,
          `An error occurred while saving the ${set.methodology} default metric set.`,
        ).message,
      )
    }
  }

  const reset = async () => {
    try {
      await resetTeamMetricDefaults(set.methodology).unwrap()
      messageApi.success(
        `${set.methodology} default metric set returned to Wayd's.`,
      )
    } catch (error) {
      messageApi.error(
        formErrorFeedback(
          error,
          `An error occurred while resetting the ${set.methodology} default metric set.`,
        ).message,
      )
    }
  }

  return (
    <Flex vertical gap="middle">
      <Section
        title="In the default set"
        hint="What a team shows, in this order, until it saves a set of its own."
      >
        <DndContext
          sensors={sensors}
          collisionDetection={closestCenter}
          onDragEnd={handleDragEnd}
        >
          <SortableContext
            items={chosen}
            strategy={verticalListSortingStrategy}
          >
            <ol
              className={styles.list}
              aria-label={`${set.methodology} default set`}
            >
              {chosen.map((code, index) => {
                const metric = byCode.get(code)
                if (!metric) return null
                return (
                  <ChosenRow
                    key={code}
                    metric={metric}
                    methodology={set.methodology}
                    position={index + 1}
                    canUpdate={canUpdate}
                    isFirst={index === 0}
                    isLast={index === chosen.length - 1}
                    canRemove={chosen.length > 1}
                    onMove={(offset) => move(index, offset)}
                    onRemove={() => setChosen(chosen.filter((c) => c !== code))}
                  />
                )
              })}
            </ol>
          </SortableContext>
        </DndContext>
      </Section>
      {leftOut.length > 0 && (
        <Section
          title="Not in the default set"
          hint="Still available to every team, which can add any of them to its own set."
        >
          <ul
            className={styles.list}
            aria-label={`Not in the ${set.methodology} default set`}
          >
            {leftOut.map((metric) => (
              <li key={metric.code} className={styles.item}>
                <div className={styles.row}>
                  <MetricText metric={metric} methodology={set.methodology} />
                  {canUpdate && (
                    <Button
                      type="text"
                      size="small"
                      icon={<PlusCircleOutlined />}
                      onClick={() => setChosen([...chosen, metric.code])}
                      aria-label={`Add ${metric.name}`}
                    />
                  )}
                </div>
              </li>
            ))}
          </ul>
        </Section>
      )}
      {canUpdate && (
        <Flex gap="small" wrap>
          <Button
            type="primary"
            onClick={save}
            loading={isSaving}
            disabled={!isDirty}
          >
            Save
          </Button>
          {isDirty && (
            <Button onClick={() => setChosen(chosenCodes(set))}>
              Discard changes
            </Button>
          )}
          {set.isCustomized && (
            <Popconfirm
              title={`Return the ${set.methodology} default set to Wayd's?`}
              description="Teams that have not saved a set of their own show the set Wayd ships."
              okText="Return to Wayd's"
              onConfirm={reset}
            >
              <Button loading={isResetting}>
                Return to Wayd&apos;s default
              </Button>
            </Popconfirm>
          )}
        </Flex>
      )}
    </Flex>
  )
}

export default MethodologyMetricSetEditor
