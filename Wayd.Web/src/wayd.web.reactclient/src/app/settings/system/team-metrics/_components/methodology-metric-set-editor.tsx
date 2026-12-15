'use client'

import {
  ArrowDownOutlined,
  ArrowUpOutlined,
  HolderOutlined,
  MinusCircleOutlined,
  PlusCircleOutlined,
} from '@ant-design/icons'
import {
  Announcements,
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
import { Button, Flex, Popconfirm, Tag, Tooltip, Typography } from 'antd'
import { FC, ReactNode, useEffect, useRef, useState } from 'react'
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

type FocusAction = 'up' | 'down' | 'remove' | 'add'

/** Marks a metric's button so focus can follow the metric when it moves. */
const focusKey = (action: FocusAction, code: string) => `${action}:${code}`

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
        {/* The list already numbers its items for a screen reader. */}
        <span className={styles.position} aria-hidden>
          {position}
        </span>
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
              data-focus-key={focusKey('up', metric.code)}
            />
            <Button
              type="text"
              size="small"
              icon={<ArrowDownOutlined />}
              disabled={isLast}
              onClick={() => onMove(1)}
              aria-label={`Move ${metric.name} down`}
              data-focus-key={focusKey('down', metric.code)}
            />
            <Tooltip
              title={
                canRemove
                  ? undefined
                  : 'A default set holds at least one metric.'
              }
            >
              <Button
                type="text"
                size="small"
                icon={<MinusCircleOutlined />}
                disabled={!canRemove}
                onClick={onRemove}
                aria-label={`Remove ${metric.name}`}
                data-focus-key={focusKey('remove', metric.code)}
              />
            </Tooltip>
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

  // Moving, adding or removing a metric disables or unmounts the button that
  // was pressed, so focus follows the metric rather than falling to the page.
  const rootRef = useRef<HTMLDivElement>(null)
  const pendingFocus = useRef<string | null>(null)
  useEffect(() => {
    const key = pendingFocus.current
    if (!key) return
    pendingFocus.current = null
    rootRef.current
      ?.querySelector<HTMLElement>(`[data-focus-key="${key}"]`)
      ?.focus()
  }, [chosen])

  const change = (next: string[], focus: string) => {
    pendingFocus.current = focus
    setChosen(next)
  }

  const describe = (id: string | number) =>
    byCode.get(String(id))?.name ?? String(id)
  const announcements: Announcements = {
    onDragStart: ({ active }) => `Picked up ${describe(active.id)}.`,
    onDragOver: ({ active, over }) =>
      over
        ? `${describe(active.id)} is over ${describe(over.id)}.`
        : `${describe(active.id)} is no longer over the list.`,
    onDragEnd: ({ active, over }) =>
      over
        ? `${describe(active.id)} was dropped on ${describe(over.id)}.`
        : `${describe(active.id)} was dropped.`,
    onDragCancel: ({ active }) =>
      `Moving ${describe(active.id)} was cancelled.`,
  }

  const move = (index: number, offset: -1 | 1) => {
    const code = chosen[index]
    const to = index + offset
    const atEnd = to === 0 || to === chosen.length - 1
    // At either end the arrow just pressed is disabled, so focus takes the other.
    const action = offset < 0 ? (atEnd ? 'down' : 'up') : atEnd ? 'up' : 'down'
    change(arrayMove(chosen, index, to), focusKey(action, code))
  }

  const remove = (code: string) =>
    change(
      chosen.filter((c) => c !== code),
      focusKey('add', code),
    )

  const add = (code: string) =>
    change([...chosen, code], focusKey('remove', code))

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
          { fieldNames: [] },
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
          { fieldNames: [] },
        ).message,
      )
    }
  }

  return (
    <Flex vertical gap="middle" ref={rootRef}>
      <Section
        title="In the default set"
        hint="What a team shows, in this order, until it saves a set of its own."
      >
        <DndContext
          sensors={sensors}
          collisionDetection={closestCenter}
          onDragEnd={handleDragEnd}
          accessibility={{ announcements }}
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
                    onRemove={() => remove(code)}
                  />
                )
              })}
            </ol>
          </SortableContext>
        </DndContext>
        {chosen.length === 0 && (
          <Text type="secondary">
            {`No metrics apply to ${set.methodology} teams.`}
          </Text>
        )}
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
                      onClick={() => add(metric.code)}
                      aria-label={`Add ${metric.name}`}
                      data-focus-key={focusKey('add', metric.code)}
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
              description={
                isDirty
                  ? 'Teams that have not saved a set of their own show the set Wayd ships. Your unsaved changes are discarded.'
                  : 'Teams that have not saved a set of their own show the set Wayd ships.'
              }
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
