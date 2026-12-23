'use client'

import { Card, Switch, Typography } from 'antd'
import Link from 'next/link'
import { useId } from 'react'
import type { FeatureFlagDto } from '@/src/services/api/wayd.schemas'
import type { FeatureFlagModuleGroup } from './group-feature-flags'
import styles from './feature-flag-module-card.module.css'

const { Text } = Typography

export interface FeatureFlagModuleCardProps {
  group: FeatureFlagModuleGroup
  /** Whether the viewer may turn flags on and off. */
  canUpdate: boolean
  onToggle: (flag: FeatureFlagDto, isEnabled: boolean) => void
}

/**
 * One module's flags. While the module is off on the Modules page, its flags
 * do nothing, so their switches are disabled and the card points there.
 */
const FeatureFlagModuleCard = ({
  group,
  canUpdate,
  onToggle,
}: FeatureFlagModuleCardProps) => {
  const { module, moduleOff, flags } = group
  const enabledCount = flags.filter((f) => f.isEnabled).length
  const moduleOffNoteId = useId()

  const title = (
    <div className={styles.titleBlock}>
      <span>{module.name}</span>
      <span className={styles.moduleDescription}>{module.description}</span>
    </div>
  )

  return (
    <Card
      title={title}
      extra={
        <Text type="secondary">
          {enabledCount} of {flags.length} on
        </Text>
      }
      size="small"
      styles={{ body: { padding: 0 } }}
    >
      {moduleOff && (
        <div id={moduleOffNoteId} className={styles.moduleOffNote}>
          {module.name} is off. Turn it on in{' '}
          <Link href="/settings/system/modules">Modules</Link> to use these
          features.
        </div>
      )}
      {flags.map((flag) => (
        <div key={flag.id} className={styles.row}>
          <div className={styles.rowText}>
            <div className={styles.rowHeading}>
              <Text strong>{flag.displayName}</Text>
              <Text code className={styles.key}>
                {flag.name}
              </Text>
            </div>
            {flag.description && (
              <span className={styles.description}>{flag.description}</span>
            )}
          </div>
          <Switch
            checked={flag.isEnabled}
            disabled={!canUpdate || moduleOff}
            aria-label={flag.displayName}
            aria-describedby={moduleOff ? moduleOffNoteId : undefined}
            onChange={(checked) => onToggle(flag, checked)}
          />
        </div>
      ))}
    </Card>
  )
}

export default FeatureFlagModuleCard
