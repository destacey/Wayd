'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import useAuth from '@/src/components/contexts/auth'
import WaydColorPicker from '@/src/components/common/wayd-color-picker'
import {
  CreateIncidentSeveritySetRequest,
  IncidentSeveritySetDto,
  IncidentSeveritySetLevelRequest,
  UpdateIncidentSeveritySetRequest,
} from '@/src/services/api/wayd.schemas'
import {
  useCreateIncidentSeveritySetMutation,
  useSetIncidentSeveritySetActiveStatusMutation,
  useUpdateIncidentSeveritySetMutation,
} from '@/src/store/features/product-management/incident-severity-sets-api'
import {
  apiErrorMessage,
  errorsByField,
  formErrorFeedback,
  toApiResponseError,
  VALIDATION_FAILED_MESSAGE,
} from '@/src/utils'
import { Button, Form, Input, Modal, Space, Typography } from 'antd'
import { useState } from 'react'
import { IncidentSeverityRank } from '@/src/app/product-management/incidents/_components/incident-severity-rank'
import DeleteIncidentSeveritySetForm from './delete-incident-severity-set-form'

const DEFAULT_LEVEL_COLORS = ['#E07A4C', '#D4A017', '#7FA3BF', '#8E9E98']

type LevelFormValue = IncidentSeveritySetLevelRequest

/** The index of the level a request key such as `levels[2].name` names. */
const levelIndexOf = (key: string): number | undefined => {
  const match = /^levels\[(\d+)\]/.exec(key)
  return match ? Number(match[1]) : undefined
}

type Props = {
  open: boolean
  onClose: () => void
  onCreated: () => void
}

export function CreateIncidentSeveritySetForm({ open, onClose, onCreated }: Props) {
  const [form] = Form.useForm<CreateIncidentSeveritySetRequest>()
  const messageApi = useMessage()
  const [create, { isLoading }] = useCreateIncidentSeveritySetMutation()

  return (
    <Modal
      title="New severity set"
      open={open}
      onCancel={onClose}
      onOk={() => form.submit()}
      confirmLoading={isLoading}
      destroyOnHidden
    >
      <Form
        form={form}
        layout="vertical"
        initialValues={{
          levels: [
            { name: '', color: DEFAULT_LEVEL_COLORS[0] },
            { name: '', color: DEFAULT_LEVEL_COLORS[1] },
          ],
        }}
        onFinish={async (values) => {
          try {
            await create({
              ...values,
              levels: values.levels.filter((l) => l.name.trim()),
            }).unwrap()
            messageApi.success('Severity set created.')
            form.resetFields()
            onCreated()
          } catch (error) {
            // A level's field is `noStyle`, which shows no message, so a 422
            // naming a level is kept off the fields (its last segment, `Name`,
            // would otherwise land on the set's name) and shows its messages.
            const { fields, message } = formErrorFeedback(
              error,
              'Could not create severity set',
              {
                fieldFor: (key) =>
                  levelIndexOf(key) === undefined ? undefined : ['levels'],
                fieldNames: [['name'], ['description']],
              },
            )
            if (fields.length > 0) form.setFields(fields)
            messageApi.error(message)
          }
        }}
      >
        <Form.Item name="name" label="Name" rules={[{ required: true }]}>
          <Input />
        </Form.Item>
        <Form.Item name="description" label="Description">
          <Input.TextArea rows={2} />
        </Form.Item>
        <Typography.Text type="secondary">
          Enter levels from most severe to least severe.
        </Typography.Text>
        <Form.List name="levels">
          {(fields, { add, remove }) => (
            <>
              {fields.map((field, index) => (
                <Space.Compact
                  key={field.key}
                  block
                  style={{ width: '100%', marginBottom: 8, marginTop: 8 }}
                >
                  <Form.Item
                    name={[field.name, 'name']}
                    noStyle
                    rules={[{ required: true, message: 'Level name is required' }]}
                  >
                    <Input placeholder="Level name" style={{ flex: 1 }} />
                  </Form.Item>
                  <Form.Item name={[field.name, 'color']} noStyle>
                    <WaydColorPicker />
                  </Form.Item>
                  {fields.length > 2 ? (
                    <Button type="link" onClick={() => remove(field.name)}>
                      Remove
                    </Button>
                  ) : null}
                </Space.Compact>
              ))}
              <Button
                type="dashed"
                onClick={() =>
                  add({
                    name: '',
                    color:
                      DEFAULT_LEVEL_COLORS[
                        Math.min(fields.length, DEFAULT_LEVEL_COLORS.length - 1)
                      ],
                  })
                }
                block
              >
                Add level
              </Button>
            </>
          )}
        </Form.List>
      </Form>
    </Modal>
  )
}

type PanelProps = {
  set: IncidentSeveritySetDto
  /**
   * Whether `set` is the server's current copy: not reloading, and not left
   * from before a reload that failed. Saving sends every level, so saving from
   * an older copy would undo the change the reload was for.
   */
  isCurrent: boolean
  onChanged: () => void
  onDeleted: () => void
}

export function IncidentSeveritySetPanel({
  set,
  isCurrent,
  onChanged,
  onDeleted,
}: PanelProps) {
  const messageApi = useMessage()
  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.IncidentSeveritySets.Update')
  const canDelete = hasPermissionClaim('Permissions.IncidentSeveritySets.Delete')

  const [update, { isLoading: saving }] = useUpdateIncidentSeveritySetMutation()
  const [setActive] = useSetIncidentSeveritySetActiveStatusMutation()
  const [deleteOpen, setDeleteOpen] = useState(false)
  /** A 422's messages for each level, by its index. */
  const [levelErrors, setLevelErrors] = useState<Record<string, string[]>>({})

  const [editedLevels, setEditedLevels] = useState<LevelFormValue[]>(() =>
    set.levels.map((l) => ({ id: l.id, name: l.name, color: l.color })),
  )
  const [sourceSet, setSourceSet] = useState(set)
  if (sourceSet !== set) {
    setSourceSet(set)
    setEditedLevels(set.levels.map((l) => ({ id: l.id, name: l.name, color: l.color })))
    setLevelErrors({})
  }

  const saveLevels = async () => {
    if (set.isSystem) {
      return
    }

    const request: UpdateIncidentSeveritySetRequest = {
      id: set.id,
      name: set.name,
      description: set.description,
      levels: editedLevels.map((level, index) => ({
        id: set.levels[index]?.id ?? level.id,
        name: level.name.trim(),
        color: level.color,
      })),
    }

    try {
      await update(request).unwrap()
      setLevelErrors({})
      messageApi.success('Severity set updated.')
      onChanged()
    } catch (error) {
      // The levels live in state, not form fields, so the hook-free mapping:
      // `levels[i]` is the i-th level sent, in the order shown.
      const response = toApiResponseError(error)
      const errors =
        response?.status === 422 && response.errors
          ? errorsByField(response.errors, (key) => {
              const index = levelIndexOf(key)
              return index === undefined ? undefined : String(index)
            })
          : {}
      setLevelErrors(errors)
      messageApi.error(
        Object.keys(errors).length > 0
          ? VALIDATION_FAILED_MESSAGE
          : // No field holds a level, so a 422 naming none shows its messages.
            formErrorFeedback(error, 'Could not update severity set', {
              fieldNames: [],
            }).message,
      )
    }
  }

  return (
    <Space orientation="vertical" style={{ width: '100%' }} size="middle">
      <Typography.Title level={5}>{set.name}</Typography.Title>
      {set.description ? (
        <Typography.Paragraph>{set.description}</Typography.Paragraph>
      ) : null}
      <Space orientation="vertical" size={4}>
        {set.levels.map((level) => (
          <IncidentSeverityRank
            key={level.id}
            name={level.name}
            color={level.color}
          />
        ))}
      </Space>

      {!set.isSystem && canUpdate ? (
        <>
          {editedLevels.map((level, index) => (
            <Space
              orientation="vertical"
              size={0}
              key={set.levels[index]?.id ?? index}
              style={{ width: '100%' }}
            >
              <Space.Compact block style={{ width: '100%' }}>
                <Input
                  value={level.name}
                  aria-label={`Level ${index + 1} name`}
                  status={levelErrors[String(index)] ? 'error' : undefined}
                  style={{ flex: 1 }}
                  onChange={(e) => {
                    const next = [...editedLevels]
                    next[index] = { ...next[index]!, name: e.target.value }
                    setEditedLevels(next)
                  }}
                />
                <WaydColorPicker
                  value={level.color}
                  onChange={(color) => {
                    const next = [...editedLevels]
                    next[index] = { ...next[index]!, color: color ?? level.color }
                    setEditedLevels(next)
                  }}
                />
              </Space.Compact>
              {levelErrors[String(index)] ? (
                <Typography.Text type="danger">
                  {levelErrors[String(index)].join(' ')}
                </Typography.Text>
              ) : null}
            </Space>
          ))}
          <Button
            type="primary"
            loading={saving}
            disabled={!isCurrent}
            onClick={() => void saveLevels()}
          >
            Save levels
          </Button>
        </>
      ) : null}

      {canUpdate && !set.isSystem ? (
        <Button
          onClick={() =>
            void setActive({ id: set.id, isActive: !set.isActive })
              .unwrap()
              .then(onChanged)
              .catch((err) =>
                messageApi.error(apiErrorMessage(err, 'Could not change status')),
              )
          }
        >
          {set.isActive ? 'Deactivate' : 'Activate'}
        </Button>
      ) : null}

      {canDelete && !set.isSystem && !set.isSelected ? (
        <Button danger onClick={() => setDeleteOpen(true)}>
          Delete
        </Button>
      ) : null}
      {deleteOpen ? (
        <DeleteIncidentSeveritySetForm
          set={set}
          onFormComplete={() => {
            setDeleteOpen(false)
            onDeleted()
          }}
          onFormCancel={() => setDeleteOpen(false)}
        />
      ) : null}
    </Space>
  )
}
