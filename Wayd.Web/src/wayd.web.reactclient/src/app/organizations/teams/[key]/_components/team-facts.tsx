'use client'

import { BusinessOrganizationLink } from '@/src/app/organizations/business-organizations/_components'
import { LabeledContent } from '@/src/components/common/content'
import LinksCard from '@/src/components/common/links/links-card'
import { LinkOwnerTypes } from '@/src/store/features/common/links-api'
import { MarkdownRenderer } from '@/src/components/common/markdown'
import {
  RecordFactsGroup,
  RecordLinkList,
} from '@/src/components/common/record'
import { formatReportingCadence } from '@/src/components/common/scheduling'
import { caseInsensitiveCompare } from '@/src/components/common/wayd-grid'
import { useFeatureFlag } from '@/src/hooks'
import {
  TeamDetailsDto,
  TeamOfTeamsDetailsDto,
} from '@/src/services/api/wayd.schemas'
import { useGetTeamOfTeamsMembershipsQuery } from '@/src/store/features/organizations/team-api'
import { formatCalendarDate, sizingMethodLabel, teamUrl } from '@/src/utils'
import { Divider, Flex, Typography } from 'antd'
import Link from 'next/link'

const { Text } = Typography

export interface TeamFactsProps {
  /** Serves both team types — the shared facts are the same on each. */
  team: TeamDetailsDto | TeamOfTeamsDetailsDto
  /** Scrum/Kanban and sizing, which only a team (not a team of teams) has. */
  operatingModel?: TeamDetailsDto['operatingModel']
  /** True for a team of teams, which alone can have child teams. */
  hasChildTeams?: boolean
}

/**
 * A team's stable facts, for the details panel.
 *
 * Two groups: what the record is, then what it is connected to. No card of its
 * own — the panel supplies the frame, and at mobile widths the same stack
 * renders inline.
 */
const TeamFacts = ({
  team,
  operatingModel,
  hasChildTeams = false,
}: TeamFactsProps) => {
  const { isEnabled: ownershipEnabled } = useFeatureFlag(
    'business-organizations',
  )
  const { data: memberships } = useGetTeamOfTeamsMembershipsQuery(
    { teamId: team.id },
    { skip: !hasChildTeams || !team.id },
  )

  // Memberships run both ways — rows where this record is the child carry its
  // own parent. Keep only the ones where it is the parent, and only those
  // currently in effect, so a closed membership does not read as a live team.
  const childTeams = (memberships ?? [])
    .filter((m) => m.parent.id === team.id && !m.end)
    .map((m) => m.child)
    .sort((a, b) => caseInsensitiveCompare(a.name, b.name))

  return (
    <>
      <Flex vertical gap={10}>
        <LabeledContent label="Type">{team.type}</LabeledContent>

        {/* The chip above shows the code, so the numeric key belongs here — it
            is what the route resolves on and what an API caller needs. */}
        <LabeledContent label="Key">{team.key}</LabeledContent>

        {operatingModel && (
          <>
            <LabeledContent label="Methodology">
              {operatingModel.methodology}
            </LabeledContent>
            <LabeledContent label="Sizing Method">
              {sizingMethodLabel(operatingModel.sizingMethod)}
            </LabeledContent>
            {operatingModel.cadenceWeeks && (
              <LabeledContent label="Cadence">
                {formatReportingCadence(operatingModel.cadenceWeeks)}
              </LabeledContent>
            )}
          </>
        )}

        <LabeledContent label="Active">
          {formatCalendarDate(team.activeDate)}
        </LabeledContent>

        {team.isActive === false && (
          <LabeledContent label="Inactive">
            {formatCalendarDate(team.inactiveDate)}
          </LabeledContent>
        )}

        {team.description && (
          <LabeledContent label="Description">
            <MarkdownRenderer markdown={team.description} />
          </LabeledContent>
        )}
      </Flex>

      <Divider size="small" style={{ margin: 0 }} />

      <RecordFactsGroup label="Relationships">
        <LabeledContent label="Parent Team">
          {team.teamOfTeams ? (
            <Link href={`/organizations/team-of-teams/${team.teamOfTeams.key}`}>
              {team.teamOfTeams.name}
            </Link>
          ) : (
            <Text type="secondary">None</Text>
          )}
        </LabeledContent>

        {ownershipEnabled && team.owner && (
          <LabeledContent
            label="Business Organization"
            tooltip="The part of the business accountable for the team. It decides nothing about who can see or change it."
          >
            <BusinessOrganizationLink organization={team.owner.organization} />
            {team.owner.inheritedFrom && (
              <Text type="secondary">
                Inherited from{' '}
                <Link href={teamUrl(team.owner.inheritedFrom)}>
                  {team.owner.inheritedFrom.name}
                </Link>
              </Text>
            )}
            {!team.owner.isSet && <Text type="secondary">No owner set</Text>}
          </LabeledContent>
        )}

        {childTeams.length > 0 && (
          <LabeledContent label="Teams">
            <RecordLinkList
              items={childTeams.map((child) => ({
                id: child.id,
                name: child.name,
                // teamUrl branches on type, so a nested team-of-teams links to
                // its own route rather than the teams one.
                href: teamUrl(child),
              }))}
            />
          </LabeledContent>
        )}
      </RecordFactsGroup>

      <Divider size="small" style={{ margin: 0 }} />

      <LinksCard
        ownerType={LinkOwnerTypes.Team}
        ownerId={team.id}
        width="100%"
      />
    </>
  )
}

export default TeamFacts
