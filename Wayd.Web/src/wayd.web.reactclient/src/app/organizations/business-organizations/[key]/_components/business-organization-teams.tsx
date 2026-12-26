'use client'

import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { renderTeamLink, WaydGrid } from '@/src/components/common/wayd-grid'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import { OwnedTeamDto } from '@/src/services/api/wayd.schemas'
import { useGetBusinessOrganizationTeamsQuery } from '@/src/store/features/organizations/business-organizations-api'
import { Typography } from 'antd'

const { Paragraph } = Typography

export interface BusinessOrganizationTeamsProps {
  organization: { id: string; isRoot: boolean }
}

/**
 * The top of each team graph the organization owns today. The top of the tree
 * also owns every graph with no owner set, so there each row says which it is.
 */
const BusinessOrganizationTeams = ({
  organization: { id, isRoot },
}: BusinessOrganizationTeamsProps) => {
  const query = useGetBusinessOrganizationTeamsQuery(id)
  const teams = query.currentData

  if (!teams && loadFailed(query)) {
    return (
      <LoadFailedAlert query={query} title="The teams could not be loaded." />
    )
  }

  const columns: ColumnDef<OwnedTeamDto, any>[] = [
    {
      id: 'name',
      accessorKey: 'name',
      header: 'Name',
      size: 280,
      cell: ({ row }) => renderTeamLink(row.original),
    },
    { id: 'code', accessorKey: 'code', header: 'Code', size: 130 },
    {
      id: 'type',
      accessorKey: 'type',
      header: 'Type',
      size: 160,
      meta: { filterType: 'set' },
    },
    ...(isRoot
      ? [
          {
            id: 'isOwnerSet',
            accessorKey: 'isOwnerSet',
            header: 'Owner Set',
            size: 130,
            meta: { columnType: 'yesNo' },
          } satisfies ColumnDef<OwnedTeamDto, any>,
        ]
      : []),
  ]

  return (
    <>
      <Paragraph type="secondary">
        {isRoot
          ? 'The teams and teams of teams with nothing above them that it owns today, including those nobody has set an owner for. Every team beneath one has the same owner.'
          : 'The teams and teams of teams with nothing above them that it owns today. Every team beneath one has the same owner. Those owned by the organizations beneath this one are on their own pages.'}
      </Paragraph>
      <WaydGrid
        variant="simple"
        columns={columns}
        data={teams ?? []}
        isLoading={!teams}
        getRowId={(team: OwnedTeamDto) => team.id}
        emptyMessage="It owns no teams today."
      />
    </>
  )
}

export default BusinessOrganizationTeams
