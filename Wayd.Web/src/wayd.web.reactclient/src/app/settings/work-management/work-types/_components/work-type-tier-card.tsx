'use client'

import { WaydEmpty, WaydList } from '@/src/components/common'
import {
  WorkTypeLevelDto,
  WorkTypeTierDto,
} from '@/src/services/api/wayd.schemas'
import { Button, Card, Typography } from 'antd'
import { useState } from 'react'
import { CreateWorkTypeLevelForm, WorkTypeLevelCard } from '.'
import { PlusOutlined } from '@ant-design/icons'
import {
  DndContext,
  DragEndEvent,
  KeyboardSensor,
  PointerSensor,
  TouchSensor,
  closestCorners,
  useSensor,
  useSensors,
} from '@dnd-kit/core'
import {
  SortableContext,
  arrayMove,
  sortableKeyboardCoordinates,
  verticalListSortingStrategy,
} from '@dnd-kit/sortable'
import { useUpdateWorkTypeLevelsOrderMutation } from '@/src/store/features/work-management/work-type-level-api'
import { WorkTypeTier } from '@/src/components/types'
import { useMessage } from '@/src/components/contexts/messaging'
import { apiErrorMessage } from '@/src/utils'

const { Text } = Typography

interface WorkTypeTierCardProps {
  tier: WorkTypeTierDto
  levels: WorkTypeLevelDto[]
  refreshLevels: () => void
  canCreateWorkTypeLevels: boolean
  canUpdateWorkTypeLevels: boolean
}

const sortOrderedLevels = (levels: WorkTypeLevelDto[]) => {
  return levels.slice().sort((a, b) => {
    return a.order - b.order
  })
}

const WorkTypeTierCard = (props: WorkTypeTierCardProps) => {
  const messageApi = useMessage()

  // Holds the optimistic drag order; re-seeded whenever the levels prop changes
  // (a refetch after create, delete or reorder).
  const [orderedLevels, setOrderedLevels] = useState<WorkTypeLevelDto[]>(() =>
    props.levels ? sortOrderedLevels(props.levels) : [],
  )
  const [seededLevels, setSeededLevels] = useState(props.levels)
  if (props.levels !== seededLevels) {
    setSeededLevels(props.levels)
    setOrderedLevels(props.levels ? sortOrderedLevels(props.levels) : [])
  }
  const [openCreateWorkTypeLevelForm, setOpenCreateWorkTypeLevelForm] =
    useState<boolean>(false)

  const canOrder = props.tier.id === WorkTypeTier.Portfolio

  const canCreateNewLevel = canOrder && props.canCreateWorkTypeLevels

  const sensors = useSensors(
    useSensor(PointerSensor),
    useSensor(TouchSensor),
    useSensor(KeyboardSensor, {
      coordinateGetter: sortableKeyboardCoordinates,
    }),
  )

  const [updateLevelsOrder] = useUpdateWorkTypeLevelsOrderMutation()

  const onCreateObjectiveFormClosed = (wasSaved: boolean) => {
    setOpenCreateWorkTypeLevelForm(false)
    if (wasSaved) {
      props.refreshLevels()
    }
  }

  const getLevelPosition = (id: string | undefined) => orderedLevels.findIndex((o) => String(o.id) === id)

  const onDragEnd = async (event: DragEndEvent) => {
    if (!canOrder) return

    const { active, over } = event

    if (active.id === over?.id) return

    const originalPosition = getLevelPosition(String(active.id))
    const newPosition = getLevelPosition(over?.id !== undefined ? String(over.id) : undefined)

    const updatedLevels = arrayMove(
      orderedLevels,
      originalPosition,
      newPosition,
    )

    setOrderedLevels(updatedLevels)

    // after optimistic update
    const changedLevelsDictionary: { [key: string]: number } = {}
    updatedLevels.forEach((o, i) => {
      const position = i + 1
      if (o.order !== position) {
        changedLevelsDictionary[o.id] = position
      }
    })

    try {
      await updateLevelsOrder({
        levels: changedLevelsDictionary,
      }).unwrap()
    } catch (error) {
      // A refused reorder refetches nothing, so put back the order shown
      // before the drag, unless a later drag or a refetch has replaced it.
      setOrderedLevels((current) =>
        current === updatedLevels ? orderedLevels : current,
      )
      messageApi.error(
        apiErrorMessage(error, 'Failed to reorder the work type levels.'),
      )
    }
  }

  return (
    <>
      <Card
        size="small"
        title={props.tier.name}
        extra={
          canCreateNewLevel && (
            <Button
              type="text"
              title="Create new work type level"
              icon={<PlusOutlined />}
              onClick={() => setOpenCreateWorkTypeLevelForm(true)}
            />
          )
        }
      >
        <Text>{props.tier.description}</Text>
        <br />
        <br />
        <DndContext
          sensors={sensors}
          collisionDetection={closestCorners}
          onDragEnd={onDragEnd}
        >
          <WaydList
            size="small"
            style={{ width: '100%' }}
            dataSource={orderedLevels}
            locale={{
              emptyText: <WaydEmpty message="No work type levels" />,
            }}
            renderItem={(level) => (
              <SortableContext
                items={orderedLevels.map((level) => level.id)}
                strategy={verticalListSortingStrategy}
              >
                <WorkTypeLevelCard
                  level={level}
                  canUpdateWorkTypeLevels={props.canUpdateWorkTypeLevels}
                  canOrder={canOrder}
                  refreshLevels={props.refreshLevels}
                />
              </SortableContext>
            )}
          />
        </DndContext>
      </Card>
      {openCreateWorkTypeLevelForm && (
        <CreateWorkTypeLevelForm
          onFormSave={() => onCreateObjectiveFormClosed(true)}
          onFormCancel={() => onCreateObjectiveFormClosed(false)}
        />
      )}
    </>
  )
}

export default WorkTypeTierCard
