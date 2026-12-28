import type { ReactNode } from 'react'
import Link from 'next/link'
import { Typography } from 'antd'
import type { FilterOptionsSource } from '@/src/components/common/wayd-grid'
import type { ColumnDef } from '@/src/components/common/wayd-grid-core'
import { RecordedElevationDto } from '@/src/services/api/wayd.schemas'
import { areasText, endingText, personName } from './recorded-elevation'

type Column = ColumnDef<RecordedElevationDto, any>

/** Text that may be cut short in the grid, with the whole of it on hover. */
const clipped = ({ getValue }: { getValue: () => unknown }): ReactNode => {
  const text = getValue() as string
  return (
    <Typography.Text
      ellipsis={{ tooltip: text }}
      style={{ fontSize: 'inherit' }}
    >
      {text}
    </Typography.Text>
  )
}

/** The columns both lists share. Names link to the person's page for a viewer who can open it. */
export const elevationColumns = (canViewUsers: boolean): Column[] => [
  {
    id: 'person',
    accessorFn: ({ person }) => personName(person),
    header: 'Person',
    size: 200,
    cell: ({ row: { original }, getValue }) =>
      canViewUsers && original.person.name != null ? (
        <Link href={`/settings/user-management/users/${original.person.id}`}>
          {getValue()}
        </Link>
      ) : (
        getValue()
      ),
  },
  {
    id: 'areas',
    accessorFn: areasText,
    header: 'Areas',
    size: 280,
    cell: clipped,
  },
  {
    id: 'reason',
    accessorKey: 'reason',
    header: 'Reason',
    size: 320,
    cell: clipped,
  },
  {
    id: 'startedAt',
    accessorKey: 'startedAt',
    header: 'Started',
    meta: { columnType: 'dateTime' },
  },
]

export const activeElevationColumns = (canViewUsers: boolean): Column[] => [
  ...elevationColumns(canViewUsers),
  {
    id: 'endsAt',
    accessorKey: 'endsAt',
    header: 'Ends',
    meta: { columnType: 'dateTime' },
  },
]

/**
 * The history's columns. The server filters people by id, so the choices come
 * from it; an elevation's end is worked out per page, so it is only shown.
 */
export const pastElevationColumns = (
  canViewUsers: boolean,
  personOptions: FilterOptionsSource,
): Column[] => [
  ...elevationColumns(canViewUsers).map((column) =>
    column.id === 'person'
      ? {
          ...column,
          meta: {
            filterType: 'set' as const,
            filterOptionsSource: personOptions,
          },
        }
      : column,
  ),
  {
    id: 'endsAt',
    accessorKey: 'endsAt',
    header: 'Ended',
    meta: { columnType: 'dateTime' },
  },
  {
    id: 'ending',
    accessorFn: endingText,
    header: 'How It Ended',
    size: 240,
    cell: clipped,
  },
]
