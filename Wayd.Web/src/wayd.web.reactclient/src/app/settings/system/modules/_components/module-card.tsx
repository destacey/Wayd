'use client'

import { Card, Flex, Popconfirm, Switch, Tag, Typography } from 'antd'
import { useEffect, useRef } from 'react'
import type { ModuleDto } from '@/src/services/api/wayd.schemas'

const { Text, Paragraph } = Typography

export interface ModuleCardProps {
  module: ModuleDto
  /** Whether the viewer may turn modules on and off. */
  canUpdate: boolean
  /** Whether this module's change is in flight. */
  isSaving: boolean
  onChange: (module: ModuleDto, isEnabled: boolean) => void
}

/**
 * One module: its switch, what it requires and what requires it. Turning a
 * module off asks first, since it disappears for everyone; the server refuses
 * a change its requirements forbid and says what is in the way.
 */
const ModuleCard = ({
  module,
  canUpdate,
  isSaving,
  onChange,
}: ModuleCardProps) => {
  const switchRef = useRef<HTMLButtonElement>(null)
  const wasSaving = useRef(false)

  // The switch is disabled while it saves, which drops keyboard focus to the
  // page; give it back unless the viewer has moved on to something else.
  useEffect(() => {
    if (wasSaving.current && !isSaving) {
      if (document.activeElement === document.body) switchRef.current?.focus()
    }
    wasSaving.current = isSaving
  }, [isSaving])

  const toggle = (
    <Switch
      ref={switchRef}
      checked={module.isEnabled}
      loading={isSaving}
      disabled={!canUpdate}
      aria-label={`${module.displayName} module`}
      onChange={(checked) => {
        if (checked) onChange(module, true)
      }}
    />
  )

  return (
    <Card
      size="small"
      title={
        <Flex vertical>
          <span>{module.displayName}</span>
          <Text type="secondary" code style={{ fontWeight: 'normal' }}>
            {module.name}
          </Text>
        </Flex>
      }
      extra={
        <Popconfirm
          disabled={!module.isEnabled || !canUpdate}
          title={`Turn off ${module.displayName}?`}
          description="Its pages, menus, endpoints, MCP tools, imports and jobs stop for everyone. Its data is kept and returns when you turn it back on."
          okText="Turn off"
          okButtonProps={{ danger: true }}
          onConfirm={() => {
            // Before the popup closes and takes the focused button with it.
            switchRef.current?.focus()
            onChange(module, false)
          }}
        >
          {toggle}
        </Popconfirm>
      }
    >
      <Paragraph style={{ marginBottom: 8 }}>{module.description}</Paragraph>
      <Flex vertical gap={4}>
        <div>
          <Text type="secondary">Requires: </Text>
          {module.requiredModules.length === 0 &&
          module.requiredPlatform.length === 0 ? (
            <Text type="secondary">Nothing</Text>
          ) : (
            <>
              {module.requiredModules.map((m) => (
                <Tag key={m.name}>{m.displayName}</Tag>
              ))}
              {module.requiredPlatform.map((p) => (
                <Tag key={p} title="Part of the platform, always on">
                  {p} (platform)
                </Tag>
              ))}
            </>
          )}
        </div>
        {module.requiredBy.length > 0 && (
          <div>
            <Text type="secondary">Required by: </Text>
            {module.requiredBy.map((m) => (
              <Tag key={m.name}>{m.displayName}</Tag>
            ))}
          </div>
        )}
      </Flex>
    </Card>
  )
}

export default ModuleCard
