'use client'

import { Typography } from 'antd'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import PageTitle from '@/src/components/common/page-title'
import { WaydGrid } from '@/src/components/common/wayd-grid'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import { useGetActiveElevationsQuery } from '@/src/store/features/user-management/access-elevations-api'
import {
  ElevationHistory,
  LIVE_QUERY,
  activeElevationColumns,
} from './_components'

const { Title } = Typography

const AdminAccessPage = () => {
  useDocumentTitle('Admin Access')
  const { hasPermissionClaim } = useAuth()
  const canViewUsers = hasPermissionClaim('Permissions.Users.View')

  const activeQuery = useGetActiveElevationsQuery(undefined, LIVE_QUERY)
  const { data: active, isLoading } = activeQuery
  const failed = loadFailed(activeQuery)

  return (
    <div className="page-gutters">
      <PageTitle title="Admin Access" />
      <Title level={5}>On now</Title>
      {failed && (
        <LoadFailedAlert
          query={activeQuery}
          title={
            active
              ? 'Who has admin access on could not be refreshed, so what is shown may be out of date.'
              : 'Failed to load who has admin access on.'
          }
        />
      )}
      {(active || !failed) && (
        <WaydGrid
          variant="simple"
          columns={activeElevationColumns(canViewUsers)}
          data={active}
          isLoading={isLoading}
          includeIdColumn={false}
          emptyMessage="No one has admin access on."
        />
      )}
      <Title level={5} style={{ marginTop: 24 }}>
        History
      </Title>
      <ElevationHistory
        canViewUsers={canViewUsers}
        refreshKey={activeQuery.startedTimeStamp}
        onRefresh={activeQuery.refetch}
      />
    </div>
  )
}

const PageWithAuthorization = authorizePage(
  AdminAccessPage,
  'Permission',
  'Permissions.AccessElevations.View',
)

export default PageWithAuthorization
