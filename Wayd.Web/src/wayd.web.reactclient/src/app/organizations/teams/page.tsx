'use client'

import PageTitle from '@/src/components/common/page-title'
import {
  WaydGrid,
  renderTeamLink,
} from '@/src/components/common/wayd-grid'
import { useMemo, useState } from 'react'
import type { ItemType } from 'antd/es/menu/interface'
import { Button } from 'antd'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import { useDocumentTitle } from '@/src/hooks/use-document-title'
import useAuth from '@/src/components/contexts/auth'
import {
  useAppSelector,
  useAppDispatch,
  useFeatureFlag,
  useLocalStorageState,
} from '@/src/hooks'
import { BusinessOrganizationLink } from '../business-organizations/_components'
import { setIncludeInactive } from '@/src/store/features/organizations/team-slice'
import { useGetTeamsQuery } from '@/src/store/features/organizations/team-api'
import { ModalCreateTeamForm } from '../_components/create-team-form'
import { TeamListItem } from '../types'
import {
  ControlItemsMenu,
  ControlItemSwitch,
} from '@/src/components/common/control-items-menu'
import { authorizePage } from '@/src/components/hoc'

const TeamListPage = () => {
  useDocumentTitle('Teams')
  const includeInactive = useAppSelector((state) => state.team.includeInactive)
  const {
    data: teams,
    isLoading,
    error,
    refetch,
  } = useGetTeamsQuery(includeInactive)
  const [isCreateOpen, setIsCreateOpen] = useState(false)
  const { isEnabled: showsOwner } = useFeatureFlag('business-organizations')
  const [groupsByOwner, setGroupsByOwner] = useLocalStorageState(
    'organizations-teams-group-by-owner',
    false,
  )

  const columns = useMemo<ColumnDef<TeamListItem, any>[]>(
    () => [
      { id: 'key', accessorKey: 'key', header: 'Key', size: 90 },
      {
        id: 'name',
        accessorKey: 'name',
        header: 'Name',
        size: 200,
        meta: { filterEnableSet: true },
        cell: ({ row }) => renderTeamLink(row.original),
      },
      { id: 'code', accessorKey: 'code', header: 'Code', size: 125 },
      {
        id: 'type',
        accessorKey: 'type',
        header: 'Type',
        meta: { filterType: 'set' },
      },
      {
        id: 'teamOfTeams',
        accessorKey: 'teamOfTeams.name',
        header: 'Team of Teams',
        size: 200,
        meta: { filterEnableSet: true },
        cell: ({ row }) => renderTeamLink(row.original.teamOfTeams),
      },
      ...(showsOwner
        ? [
            {
              id: 'owner',
              // Two organizations may share a name, so the code tells their
              // filter values and groups apart.
              accessorFn: ({ owner }: TeamListItem) =>
                owner &&
                `${owner.organization.name} (${owner.organization.code})`,
              header: 'Business Organization',
              size: 240,
              meta: { filterEnableSet: true },
              cell: ({ row }) =>
                row.original.owner && (
                  <BusinessOrganizationLink
                    organization={row.original.owner.organization}
                  />
                ),
            } satisfies ColumnDef<TeamListItem, any>,
          ]
        : []),
      {
        id: 'isActive',
        accessorKey: 'isActive',
        header: 'Active',
        meta: { columnType: 'yesNo' },
      },
    ],
    [showsOwner],
  )

  const dispatch = useAppDispatch()

  const { hasPermissionClaim } = useAuth()
  const canCreateTeam = hasPermissionClaim('Permissions.Teams.Create')
  const showActions = canCreateTeam

  const actions = () => {
    if (!showActions) return null
    return (
      <>
        {canCreateTeam && (
          <Button onClick={() => setIsCreateOpen(true)}>
            Create Team
          </Button>
        )}
      </>
    )
  }

  const onIncludeInactiveChange = (checked: boolean) => {
    dispatch(setIncludeInactive(checked))
  }

  const controlItems: ItemType[] = [
    {
      label: (
        <ControlItemSwitch
          label="Include Inactive"
          checked={includeInactive}
          onChange={onIncludeInactiveChange}
        />
      ),
      key: 'include-inactive',
      onClick: () => onIncludeInactiveChange(!includeInactive),
    },
    ...(showsOwner
      ? [
          {
            label: (
              <ControlItemSwitch
                label="Group by Business Organization"
                checked={groupsByOwner}
                onChange={setGroupsByOwner}
              />
            ),
            key: 'group-by-owner',
            onClick: () => setGroupsByOwner(!groupsByOwner),
          },
        ]
      : []),
  ]

  return (
    <div className="page-gutters">
      <PageTitle title="Teams" actions={actions()} />
      <WaydGrid
        columns={columns}
        data={teams ?? []}
        onRefresh={() => {
          refetch()
        }}
        isLoading={isLoading}
        csvFileName="teams"
        persistStateKey="organizations-teams"
        grouping={showsOwner && groupsByOwner ? ['owner'] : undefined}
        rightSlot={<ControlItemsMenu items={controlItems} />}
      />
      {isCreateOpen && (
        <ModalCreateTeamForm
          open={isCreateOpen}
          onClose={() => setIsCreateOpen(false)}
        />
      )}
    </div>
  )
}

const TeamListPageWithAuthorization = authorizePage(
  TeamListPage,
  'Permission',
  'Permissions.Teams.View',
)

export default TeamListPageWithAuthorization
