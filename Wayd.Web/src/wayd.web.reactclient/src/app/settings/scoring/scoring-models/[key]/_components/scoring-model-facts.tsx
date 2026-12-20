'use client'

import { LabeledContent } from '@/src/components/common/content'
import { ScoringModelDetailsDto } from '@/src/services/api/wayd.schemas'
import { Flex } from 'antd'
import { versionStateLabel } from './scoring-model-version-labels'

export interface ScoringModelFactsProps {
  /** The model, with the version on show. */
  scoringModel: ScoringModelDetailsDto
}

/**
 * A scoring model's stable facts, and those of the version on show, for the details panel.
 *
 * Facts rather than a tab of their own, so they show alongside whichever
 * section is open.
 */
const ScoringModelFacts = ({ scoringModel }: ScoringModelFactsProps) => (
  <Flex vertical gap={10}>
    <LabeledContent label="Key">{scoringModel.key}</LabeledContent>
    <LabeledContent label="State">{scoringModel.state?.name}</LabeledContent>
    {scoringModel.description && (
      <LabeledContent label="Description">
        {scoringModel.description}
      </LabeledContent>
    )}
    <LabeledContent label="Version">
      {scoringModel.version} ·{' '}
      {versionStateLabel(scoringModel.versionState?.name)}
    </LabeledContent>
    {scoringModel.changeNote && (
      <LabeledContent label="Change Note">
        {scoringModel.changeNote}
      </LabeledContent>
    )}
  </Flex>
)

export default ScoringModelFacts
