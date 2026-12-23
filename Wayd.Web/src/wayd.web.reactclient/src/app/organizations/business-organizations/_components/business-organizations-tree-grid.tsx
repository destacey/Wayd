'use client'

import { WaydGrid } from '@/src/components/common/wayd-grid'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import treeGridStyles from '@/src/components/common/wayd-grid/wayd-grid.module.css'
import { BusinessOrganizationTreeNodeDto } from '@/src/services/api/wayd.schemas'
import { CaretDownOutlined, CaretRightOutlined } from '@ant-design/icons'
import { Button, Flex } from 'antd'
import Link from 'next/link'
import { ReactNode } from 'react'
import {
  buildBusinessOrganizationTree,
  BusinessOrganizationNode,
} from './business-organization-tree'

export interface BusinessOrganizationsTreeGridProps {
  organizations: BusinessOrganizationTreeNodeDto[]
  isLoading: boolean
  refetch: () => void
  rightSlot?: ReactNode
}

const columns: ColumnDef<BusinessOrganizationNode, any>[] = [
  {
    id: 'name',
    accessorKey: 'name',
    header: 'Name',
    size: 420,
    // The grid renders rows flat and leaves depth to the cell.
    cell: ({ row }) => (
      <Flex align="center" gap={0} className={treeGridStyles.nameCell}>
        {Array.from({ length: row.depth }).map((_, index) => (
          <span key={index} className={treeGridStyles.indentSpacer} />
        ))}
        {row.getCanExpand() ? (
          <Button
            type="text"
            size="small"
            aria-label={`${row.getIsExpanded() ? 'Collapse' : 'Expand'} ${row.original.name}`}
            icon={
              row.getIsExpanded() ? (
                <CaretDownOutlined />
              ) : (
                <CaretRightOutlined />
              )
            }
            onClick={row.getToggleExpandedHandler()}
            className={treeGridStyles.expanderBtn}
          />
        ) : (
          <span className={treeGridStyles.indentSpacer} />
        )}
        <Link
          href={`/organizations/business-organizations/${row.original.key}`}
        >
          {row.original.name}
        </Link>
      </Flex>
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
  { id: 'level', accessorKey: 'level', header: 'Level', size: 100 },
]

/** The business organizations of one day, each beneath its parent. */
const BusinessOrganizationsTreeGrid = ({
  organizations,
  isLoading,
  refetch,
  rightSlot,
}: BusinessOrganizationsTreeGridProps) => (
  <WaydGrid<BusinessOrganizationNode>
    columns={columns}
    data={buildBusinessOrganizationTree(organizations)}
    getSubRows={(row) => row.children}
    onRefresh={async () => refetch()}
    isLoading={isLoading}
    csvFileName="business-organizations-tree"
    persistStateKey="organizations-business-organizations-tree"
    rightSlot={rightSlot}
    emptyMessage="No business organizations that day."
  />
)

export default BusinessOrganizationsTreeGrid
