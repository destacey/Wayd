'use client'

import { BusinessOrganizationLink } from '@/src/app/organizations/business-organizations/_components'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { LabeledContent } from '@/src/components/common/content'
import { WaydGrid } from '@/src/components/common/wayd-grid'
import {
  createActionsColumn,
  type ColumnDef,
} from '@/src/components/common/wayd-grid-core'
import {
  RecordOwnerDetailsDto,
  RecordOwnerPeriodDto,
} from '@/src/services/api/wayd.schemas'
import {
  type OwnershipSubject,
  useGetRecordOwnerQuery,
} from '@/src/store/features/organizations/record-owners-api'
import { Skeleton, Typography } from 'antd'
import { useState } from 'react'
import RecordOwnerForm from './record-owner-form'

const { Paragraph, Text } = Typography

export interface RecordOwnerSectionProps {
  subject: OwnershipSubject
}

/** Where today's owner comes from. */
const explainOwner = ({ setOn, isInherited }: RecordOwnerDetailsDto) => {
  if (!setOn)
    return 'No owner is set, so it belongs to the top of the business organization tree.'
  if (isInherited)
    return setOn.name
      ? `Inherited from ${setOn.name}.`
      : 'Inherited from the record above it.'
  return 'Set on this record.'
}

/**
 * Which business organization owns a record today and why, and every owner set
 * on the record itself. A period that was recorded wrongly is corrected here.
 */
const RecordOwnerSection = ({ subject }: RecordOwnerSectionProps) => {
  const query = useGetRecordOwnerQuery(subject)
  const details = query.currentData
  const [correcting, setCorrecting] = useState<RecordOwnerPeriodDto | null>(
    null,
  )

  if (!details && loadFailed(query)) {
    return (
      <LoadFailedAlert query={query} title="The owner could not be loaded." />
    )
  }

  if (!details) return <Skeleton active />

  const { owner, isInherited, canAssign, periods } = details

  const columns: ColumnDef<RecordOwnerPeriodDto, any>[] = [
    ...(canAssign
      ? [
          createActionsColumn<RecordOwnerPeriodDto>({
            getItems: (period) => [
              {
                key: 'correct',
                label: 'Correct',
                onClick: () => setCorrecting(period),
              },
            ],
            ariaLabel: 'Owner period actions',
          }),
        ]
      : []),
    {
      id: 'organization',
      accessorKey: 'organization.name',
      header: 'Business Organization',
      size: 280,
      cell: ({ row }) => (
        <BusinessOrganizationLink organization={row.original.organization} />
      ),
    },
    { id: 'code', accessorKey: 'organization.code', header: 'Code', size: 130 },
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
      <LabeledContent label="Owner today">
        <BusinessOrganizationLink organization={owner} />
        <Text type="secondary">{explainOwner(details)}</Text>
      </LabeledContent>

      <Paragraph type="secondary" style={{ marginTop: 16 }}>
        {isInherited
          ? 'Owners set on the record itself count only on days it has nothing above it. Change the owner at the top of the hierarchy instead.'
          : 'Owners set on the record itself. They count only on days it has nothing above it.'}
      </Paragraph>
      <WaydGrid
        variant="simple"
        columns={columns}
        data={periods}
        getRowId={(period: RecordOwnerPeriodDto) => period.id}
        emptyMessage="No owner has been set on this record."
      />

      {correcting && (
        <RecordOwnerForm
          subject={subject}
          period={correcting}
          onFormComplete={() => setCorrecting(null)}
          onFormCancel={() => setCorrecting(null)}
        />
      )}
    </>
  )
}

export default RecordOwnerSection
