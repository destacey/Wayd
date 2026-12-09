'use client'

import { LabeledContent } from '@/src/components/common/content'
import { ProjectLifecycleDetailsDto } from '@/src/services/api/wayd.schemas'
import { Flex } from 'antd'

export interface ProjectLifecycleFactsProps {
  lifecycle: ProjectLifecycleDetailsDto
}

/**
 * A project lifecycle's stable facts, for the details panel.
 *
 * Facts rather than a tab of their own, so they show alongside the stages,
 * which are what a lifecycle is.
 */
const ProjectLifecycleFacts = ({ lifecycle }: ProjectLifecycleFactsProps) => (
  <Flex vertical gap={10}>
    <LabeledContent label="Key">{lifecycle.key}</LabeledContent>
    <LabeledContent label="State">{lifecycle.state?.name}</LabeledContent>
    {lifecycle.description && (
      <LabeledContent label="Description">
        {lifecycle.description}
      </LabeledContent>
    )}
  </Flex>
)

export default ProjectLifecycleFacts
