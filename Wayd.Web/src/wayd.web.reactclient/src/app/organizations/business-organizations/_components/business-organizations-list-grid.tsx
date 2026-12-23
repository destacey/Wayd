'use client'

import { WaydGrid } from '@/src/components/common/wayd-grid'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import { BusinessOrganizationListDto } from '@/src/services/api/wayd.schemas'
import Link from 'next/link'
import { ReactNode } from 'react'

export interface BusinessOrganizationsListGridProps {
  organizations: BusinessOrganizationListDto[]
  isLoading: boolean
  refetch: () => void
  rightSlot?: ReactNode
}

const href = (key: number) => `/organizations/business-organizations/${key}`

const columns: ColumnDef<BusinessOrganizationListDto, any>[] = [
  {
    id: 'name',
    accessorKey: 'name',
    header: 'Name',
    size: 280,
    cell: ({ row }) => (
      <Link href={href(row.original.key)}>{row.original.name}</Link>
    ),
  },
  { id: 'code', accessorKey: 'code', header: 'Code', size: 130 },
  {
    id: 'levelLabel',
    accessorFn: (row) => row.levelLabel ?? '',
    header: 'Level Label',
    size: 180,
    meta: { filterType: 'set' },
  },
  {
    id: 'state',
    accessorKey: 'state',
    header: 'State',
    size: 120,
    meta: { filterType: 'set' },
  },
  {
    id: 'parent',
    accessorFn: (row) => row.parent?.name ?? '',
    header: 'Parent Today',
    size: 240,
    meta: { filterType: 'set' },
    cell: ({ row }) =>
      row.original.parent ? (
        <Link href={href(row.original.parent.key)}>
          {row.original.parent.name}
        </Link>
      ) : null,
  },
  {
    id: 'startsOn',
    accessorKey: 'startsOn',
    header: 'Start Date',
    size: 140,
    meta: { columnType: 'dateOnly' },
  },
  {
    id: 'endsOn',
    accessorKey: 'endsOn',
    header: 'Last Day',
    size: 140,
    meta: { columnType: 'dateOnly' },
  },
]

/** Business organizations as a flat list, which holds those outside today's tree too. */
const BusinessOrganizationsListGrid = ({
  organizations,
  isLoading,
  refetch,
  rightSlot,
}: BusinessOrganizationsListGridProps) => (
  <WaydGrid<BusinessOrganizationListDto>
    columns={columns}
    data={organizations}
    onRefresh={async () => refetch()}
    isLoading={isLoading}
    csvFileName="business-organizations"
    persistStateKey="organizations-business-organizations-list"
    rightSlot={rightSlot}
    emptyMessage="No business organizations found."
  />
)

export default BusinessOrganizationsListGrid
