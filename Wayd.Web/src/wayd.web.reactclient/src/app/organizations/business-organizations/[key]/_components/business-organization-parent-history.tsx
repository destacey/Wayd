'use client'

import ConfirmForm from '@/src/components/common/forms/confirm-form'
import { WaydGrid } from '@/src/components/common/wayd-grid'
import {
  createActionsColumn,
  type ColumnDef,
} from '@/src/components/common/wayd-grid-core'
import useAuth from '@/src/components/contexts/auth'
import {
  BusinessOrganizationDetailsDto,
  BusinessOrganizationParentPeriodDto,
} from '@/src/services/api/wayd.schemas'
import { useCancelBusinessOrganizationMoveMutation } from '@/src/store/features/organizations/business-organizations-api'
import { formatCalendarDate } from '@/src/utils'
import type { ItemType } from 'antd/es/menu/interface'
import Link from 'next/link'
import { useState } from 'react'
import PlaceBusinessOrganizationForm from './place-business-organization-form'

export interface BusinessOrganizationParentHistoryProps {
  organization: BusinessOrganizationDetailsDto
}

/**
 * Every parent the organization has had, has and will have. A period that was
 * recorded wrongly is corrected here, and one opened by a move that did not
 * happen is canceled, which gives its days back to the parent before.
 */
const BusinessOrganizationParentHistory = ({
  organization,
}: BusinessOrganizationParentHistoryProps) => {
  const [active, setActive] = useState<{
    dialog: 'correct' | 'cancel'
    period: BusinessOrganizationParentPeriodDto
  } | null>(null)
  const { hasPermissionClaim } = useAuth()
  const canManage = hasPermissionClaim(
    'Permissions.BusinessOrganizations.Manage',
  )
  const [cancelMove] = useCancelBusinessOrganizationMoveMutation()
  const close = () => setActive(null)

  const { parentPeriods } = organization
  const before = (period: BusinessOrganizationParentPeriodDto) =>
    parentPeriods[parentPeriods.findIndex((p) => p.id === period.id) - 1]

  const getActionItems = (
    period: BusinessOrganizationParentPeriodDto,
  ): ItemType[] => [
    {
      key: 'correct',
      label: 'Correct',
      onClick: () => setActive({ dialog: 'correct', period }),
    },
    // The first period opened with the organization, not with a move.
    ...(before(period)
      ? [
          {
            key: 'cancel',
            label: 'Cancel Move',
            onClick: () => setActive({ dialog: 'cancel', period }),
          },
        ]
      : []),
  ]

  const columns: ColumnDef<BusinessOrganizationParentPeriodDto, any>[] = [
    ...(canManage
      ? [
          createActionsColumn<BusinessOrganizationParentPeriodDto>({
            getItems: getActionItems,
            ariaLabel: 'Parent period actions',
          }),
        ]
      : []),
    {
      id: 'parent',
      accessorKey: 'parent.name',
      header: 'Parent',
      size: 280,
      cell: ({ row }) => (
        <Link
          href={`/organizations/business-organizations/${row.original.parent.key}`}
        >
          {row.original.parent.name}
        </Link>
      ),
    },
    { id: 'code', accessorKey: 'parent.code', header: 'Code', size: 130 },
    {
      id: 'start',
      accessorKey: 'start',
      header: 'Start Date',
      size: 140,
      meta: { columnType: 'dateOnly' },
    },
    {
      id: 'end',
      accessorKey: 'end',
      header: 'Last Day',
      size: 140,
      meta: { columnType: 'dateOnly' },
    },
  ]

  return (
    <>
      <WaydGrid
        variant="simple"
        columns={columns}
        data={parentPeriods}
        getRowId={(period: BusinessOrganizationParentPeriodDto) => period.id}
        emptyMessage="The top of the tree has no parent."
      />

      {active?.dialog === 'correct' && (
        <PlaceBusinessOrganizationForm
          organization={organization}
          period={active.period}
          onFormComplete={close}
          onFormCancel={close}
        />
      )}
      {active?.dialog === 'cancel' && (
        <ConfirmForm
          title={`Cancel the move to ${active.period.parent.name}?`}
          okText="Cancel Move"
          cancelText="Keep Move"
          onConfirm={() =>
            cancelMove({
              id: organization.id,
              periodId: active.period.id,
            }).unwrap()
          }
          successMessage="Move canceled."
          failureMessage="The move could not be canceled."
          onFormComplete={close}
          onFormCancel={close}
        >
          {`Use this when the move will not happen, or never did. ${organization.name} stays beneath ${before(active.period)?.parent.name} from ${formatCalendarDate(active.period.start)}.`}
        </ConfirmForm>
      )}
    </>
  )
}

export default BusinessOrganizationParentHistory
