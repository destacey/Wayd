'use client'

import { LabeledContent } from '@/src/components/common/content'
import { MarkdownRenderer } from '@/src/components/common/markdown'
import { RecordLinkList } from '@/src/components/common/record'
import {
  BusinessOrganizationDetailsDto,
  BusinessOrganizationReferenceDto,
} from '@/src/services/api/wayd.schemas'
import { formatCalendarDate } from '@/src/utils'
import { Breadcrumb, Flex, Typography } from 'antd'
import Link from 'next/link'

const { Text } = Typography

export interface BusinessOrganizationOverviewProps {
  organization: BusinessOrganizationDetailsDto
}

const href = (organization: BusinessOrganizationReferenceDto) =>
  `/organizations/business-organizations/${organization.key}`

/** Why an organization has no place in today's tree; undefined when it has one. */
const outsideTheTree = ({
  state,
  startsOn,
  endsOn,
}: BusinessOrganizationDetailsDto): string | undefined => {
  if (state === 'Planned')
    return `Not in the tree yet. It starts on ${formatCalendarDate(startsOn)}.`
  if (state === 'Ended')
    return `No longer in the tree. Its last day was ${formatCalendarDate(endsOn)}.`
  return undefined
}

/** What the organization is for, and what is above and beneath it today. */
const BusinessOrganizationOverview = ({
  organization,
}: BusinessOrganizationOverviewProps) => {
  const { description, isRoot, ancestors, children } = organization
  const outside = outsideTheTree(organization)

  return (
    <Flex vertical gap={20}>
      <LabeledContent label="Description">
        {description ? (
          <MarkdownRenderer markdown={description} />
        ) : (
          <Text type="secondary">No description</Text>
        )}
      </LabeledContent>

      {outside ? (
        <Text>{outside}</Text>
      ) : (
        <>
          <LabeledContent label="Above it today">
            {isRoot ? (
              <Text type="secondary">Nothing: it is the top of the tree.</Text>
            ) : (
              <Breadcrumb
                items={ancestors.map((ancestor) => ({
                  key: ancestor.id,
                  title: <Link href={href(ancestor)}>{ancestor.name}</Link>,
                }))}
              />
            )}
          </LabeledContent>
          <LabeledContent label="Directly beneath it today">
            {children.length > 0 ? (
              <RecordLinkList
                items={children.map((child) => ({
                  id: child.id,
                  name: `${child.name} (${child.code})`,
                  href: href(child),
                }))}
              />
            ) : (
              <Text type="secondary">Nothing</Text>
            )}
          </LabeledContent>
        </>
      )}
    </Flex>
  )
}

export default BusinessOrganizationOverview
