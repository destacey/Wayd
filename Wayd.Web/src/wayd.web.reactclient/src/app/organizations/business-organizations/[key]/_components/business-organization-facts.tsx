'use client'

import { LabeledContent } from '@/src/components/common/content'
import {
  RecordFactsGroup,
  RecordLinkList,
} from '@/src/components/common/record'
import { BusinessOrganizationDetailsDto } from '@/src/services/api/wayd.schemas'
import { formatCalendarDate } from '@/src/utils'
import { Divider, Typography } from 'antd'

const { Text } = Typography

export interface BusinessOrganizationFactsProps {
  organization: BusinessOrganizationDetailsDto
}

/** The organization's stable facts, for the details panel. */
const BusinessOrganizationFacts = ({
  organization,
}: BusinessOrganizationFactsProps) => {
  const { key, levelLabel, level, isRoot, startsOn, endsOn, ancestors } =
    organization
  const parent = ancestors.at(-1)

  return (
    <>
      <RecordFactsGroup label="Record">
        <LabeledContent label="Key">{key}</LabeledContent>
        <LabeledContent
          label="Level Label"
          tooltip="What your company calls this kind of organization. It changes nothing else."
        >
          {levelLabel ?? <Text type="secondary">None</Text>}
        </LabeledContent>
        <LabeledContent
          label="Level"
          tooltip="How deep it sits today. The top of the tree is level 1."
        >
          {level ?? <Text type="secondary">Not in the tree today</Text>}
        </LabeledContent>
        {!isRoot && (
          <>
            <LabeledContent label="Start Date">
              {formatCalendarDate(startsOn)}
            </LabeledContent>
            <LabeledContent label="Last Day">
              {endsOn ? (
                formatCalendarDate(endsOn)
              ) : (
                <Text type="secondary">None</Text>
              )}
            </LabeledContent>
          </>
        )}
      </RecordFactsGroup>

      {parent && (
        <>
          <Divider size="small" style={{ margin: 0 }} />
          <RecordFactsGroup label="Relationships">
            <LabeledContent label="Parent">
              <RecordLinkList
                items={[
                  {
                    id: parent.id,
                    name: parent.name,
                    href: `/organizations/business-organizations/${parent.key}`,
                  },
                ]}
              />
            </LabeledContent>
          </RecordFactsGroup>
        </>
      )}
    </>
  )
}

export default BusinessOrganizationFacts
