'use client'

import { ScoringModelVersionListDto } from '@/src/services/api/wayd.schemas'
import { Select, Tag } from 'antd'
import { versionStateLabel } from './scoring-model-version-labels'

export interface ScoringModelVersionPickerProps {
  /** The model's versions, newest first. */
  versions: ScoringModelVersionListDto[]
  /** The number of the version on show. */
  value: number
  onChange: (version: number) => void
}

const versionLabel = (version: number, state: string | undefined) =>
  `Version ${version} · ${versionStateLabel(state)}`

/**
 * Which of a scoring model's versions the page shows. A model with one version has nothing to choose, so it is
 * named in a tag instead.
 */
const ScoringModelVersionPicker = ({
  versions,
  value,
  onChange,
}: ScoringModelVersionPickerProps) => {
  if (versions.length <= 1) {
    const only = versions[0]
    return only ? (
      <Tag style={{ marginInlineEnd: 0 }}>
        {versionLabel(only.version, only.state?.name)}
      </Tag>
    ) : null
  }

  return (
    <Select
      size="small"
      aria-label="Version"
      value={value}
      onChange={onChange}
      popupMatchSelectWidth={false}
      options={versions.map((v) => ({
        value: v.version,
        label: versionLabel(v.version, v.state?.name),
        title: v.changeNote ?? undefined,
      }))}
    />
  )
}

export default ScoringModelVersionPicker
