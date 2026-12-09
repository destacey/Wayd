'use client'

import { LabeledContent } from '@/src/components/common/content'
import { ScoringModelDetailsDto } from '@/src/services/api/wayd.schemas'
import { Flex } from 'antd'

export interface ScoringModelFactsProps {
  scoringModel: ScoringModelDetailsDto
}

/**
 * A scoring model's stable facts, for the details panel.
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
  </Flex>
)

export default ScoringModelFacts
