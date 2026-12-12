'use client'

import {
  ExpandableContent,
  LabeledContent,
} from '@/src/components/common/content'
import { MarkdownRenderer } from '@/src/components/common/markdown'
import { WorkItemDetailsDto } from '@/src/services/api/wayd.schemas'
import { Card, Flex, Typography } from 'antd'

const { Text } = Typography

const NOT_PROVIDED = 'Not provided'

export interface WorkItemDescriptionProps {
  workItem: WorkItemDetailsDto
}

const RichText = ({ markdown }: { markdown: string }) => (
  <ExpandableContent lines={12}>
    <MarkdownRenderer markdown={markdown} imagesAsLinks />
  </ExpandableContent>
)

/**
 * What the work item asks for, as written in the system it is synced from.
 *
 * Description and acceptance criteria always show, so a missing one is
 * visible. Repro steps show only when present, since only bugs carry them.
 */
const WorkItemDescription = ({ workItem }: WorkItemDescriptionProps) => (
  <Card size="small">
    <Flex vertical gap={10}>
      <LabeledContent label="Description">
        {workItem.description ? (
          <RichText markdown={workItem.description} />
        ) : (
          <Text type="secondary">{NOT_PROVIDED}</Text>
        )}
      </LabeledContent>

      <LabeledContent label="Acceptance Criteria">
        {workItem.acceptanceCriteria ? (
          <RichText markdown={workItem.acceptanceCriteria} />
        ) : (
          <Text type="secondary">{NOT_PROVIDED}</Text>
        )}
      </LabeledContent>

      {workItem.reproSteps && (
        <LabeledContent label="Repro Steps">
          <RichText markdown={workItem.reproSteps} />
        </LabeledContent>
      )}
    </Flex>
  </Card>
)

export default WorkItemDescription
