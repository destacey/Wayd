'use client'

import { LoadFailedAlert, loadFailed, PageTitle } from '@/src/components/common'
import {
  ControlItemsMenu,
  ControlItemSwitch,
} from '@/src/components/common/control-items-menu'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetBusinessOrganizationsQuery,
  useGetBusinessOrganizationTreeQuery,
} from '@/src/store/features/organizations/business-organizations-api'
import {
  type CalendarDate,
  parseCalendarDate,
  toCalendarDate,
} from '@/src/utils'
import { ClusterOutlined, MenuOutlined } from '@ant-design/icons'
import { Button, DatePicker, Flex, Segmented, Typography } from 'antd'
import type { SegmentedLabeledOption } from 'antd/es/segmented'
import { usePathname, useRouter, useSearchParams } from 'next/navigation'
import { Suspense, useState } from 'react'
import {
  BusinessOrganizationForm,
  BusinessOrganizationsListGrid,
  BusinessOrganizationsTreeGrid,
} from './_components'
import BusinessOrganizationsLoading from './loading'

const { Text } = Typography

type BusinessOrganizationsView = 'Tree' | 'List'

const viewOptions: SegmentedLabeledOption[] = [
  {
    value: 'Tree',
    icon: <ClusterOutlined alt="Tree view" title="Tree view" />,
  },
  { value: 'List', icon: <MenuOutlined alt="List view" title="List view" /> },
]

/** The day in the URL, or undefined for one that is missing or not a real day. */
const parseAsAt = (value: string | null): CalendarDate | undefined => {
  if (!value) return undefined
  // An impossible day such as 2026-02-31 rolls over to another when parsed.
  const day = toCalendarDate(parseCalendarDate(value as CalendarDate))
  return day === value ? day : undefined
}

/** The company's structure: its tree on a chosen day, or every organization as a list. */
const BusinessOrganizationsPage = () => {
  useDocumentTitle('Business Organizations')
  const [view, setView] = useState<BusinessOrganizationsView>('Tree')
  const [includeEnded, setIncludeEnded] = useState(false)
  const [isCreateOpen, setIsCreateOpen] = useState(false)

  const router = useRouter()
  const pathname = usePathname()
  const searchParams = useSearchParams()
  const asAt = parseAsAt(searchParams.get('asAt'))

  const { hasPermissionClaim } = useAuth()
  const canManage = hasPermissionClaim(
    'Permissions.BusinessOrganizations.Manage',
  )

  const isTree = view === 'Tree'
  const treeQuery = useGetBusinessOrganizationTreeQuery(asAt, { skip: !isTree })
  const listQuery = useGetBusinessOrganizationsQuery(
    { includeEnded },
    { skip: isTree },
  )
  // Only the chosen day's rows: the last day's would be read as this one's.
  const tree = treeQuery.currentData
  const list = listQuery.data

  // In the URL so that a link shows the reader the same day.
  const onAsAtChange = (day: CalendarDate | undefined) => {
    const next = new URLSearchParams(searchParams.toString())
    if (day) next.set('asAt', day)
    else next.delete('asAt')
    const query = next.toString()
    router.replace(query ? `${pathname}?${query}` : pathname, { scroll: false })
  }

  const viewSelector = (
    <Segmented
      options={viewOptions}
      value={view}
      onChange={(value) => setView(value as BusinessOrganizationsView)}
    />
  )

  const shownDay = asAt ?? tree?.asAt

  const asAtPicker = (
    <Flex align="center" gap="small" wrap>
      <Text id="business-organizations-as-of">As of</Text>
      <DatePicker
        aria-labelledby="business-organizations-as-of"
        value={shownDay ? parseCalendarDate(shownDay) : null}
        onChange={(value) =>
          onAsAtChange(value ? toCalendarDate(value) : undefined)
        }
        allowClear={false}
      />
      {asAt && (
        <Button type="link" onClick={() => onAsAtChange(undefined)}>
          Back to today
        </Button>
      )}
    </Flex>
  )

  const onIncludeEndedChange = (checked: boolean) => setIncludeEnded(checked)

  const renderTree = () =>
    !tree && loadFailed(treeQuery) ? (
      <LoadFailedAlert
        query={treeQuery}
        title="The business organizations could not be loaded."
      />
    ) : (
      <BusinessOrganizationsTreeGrid
        organizations={tree?.organizations ?? []}
        isLoading={!tree}
        refetch={treeQuery.refetch}
        rightSlot={viewSelector}
      />
    )

  const renderList = () =>
    !list && loadFailed(listQuery) ? (
      <LoadFailedAlert
        query={listQuery}
        title="The business organizations could not be loaded."
      />
    ) : (
      <BusinessOrganizationsListGrid
        organizations={list ?? []}
        isLoading={listQuery.isLoading}
        refetch={listQuery.refetch}
        rightSlot={
          <>
            <ControlItemsMenu
              items={[
                {
                  key: 'include-ended',
                  label: (
                    <ControlItemSwitch
                      label="Include Ended"
                      checked={includeEnded}
                      onChange={onIncludeEndedChange}
                    />
                  ),
                  onClick: () => onIncludeEndedChange(!includeEnded),
                },
              ]}
            />
            {viewSelector}
          </>
        }
      />
    )

  return (
    <div className="page-gutters">
      <PageTitle
        title="Business Organizations"
        actions={
          canManage ? (
            <Button onClick={() => setIsCreateOpen(true)}>
              Create Business Organization
            </Button>
          ) : null
        }
      />
      {isTree && <div style={{ marginBottom: 12 }}>{asAtPicker}</div>}
      {isTree ? renderTree() : renderList()}

      {isCreateOpen && (
        <BusinessOrganizationForm
          onFormComplete={() => setIsCreateOpen(false)}
          onFormCancel={() => setIsCreateOpen(false)}
        />
      )}
    </div>
  )
}

const BusinessOrganizationsPageWithSuspense = () => (
  <Suspense fallback={<BusinessOrganizationsLoading />}>
    <BusinessOrganizationsPage />
  </Suspense>
)

const BusinessOrganizationsPageWithAuthorization = requireFeatureFlag(
  authorizePage(
    BusinessOrganizationsPageWithSuspense,
    'Permission',
    'Permissions.BusinessOrganizations.View',
  ),
  'business-organizations',
)

export default BusinessOrganizationsPageWithAuthorization
