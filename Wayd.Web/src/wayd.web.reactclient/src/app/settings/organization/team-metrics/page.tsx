'use client'

import { Card, Flex, Skeleton, Tag } from 'antd'
import PageTitle from '@/src/components/common/page-title'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { authorizePage } from '@/src/components/hoc'
import useAuth from '@/src/components/contexts/auth'
import { useDocumentTitle } from '@/src/hooks'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import {
  TEAM_METRIC_DEFAULTS_ACTIVITY_ID,
  useGetTeamMetricDefaultsActivitiesQuery,
  useGetTeamMetricDefaultsQuery,
  useLazyGetTeamMetricDefaultsActivitiesQuery,
} from '@/src/store/features/admin/system-settings-api'
import MethodologyMetricSetEditor from './_components/methodology-metric-set-editor'

const TeamMetricsSettingsPage = () => {
  useDocumentTitle('Organization - Team Metrics')

  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.SystemSettings.Update')

  const defaultsQuery = useGetTeamMetricDefaultsQuery()

  const activitiesQuery = useGetTeamMetricDefaultsActivitiesQuery({
    idOrKey: TEAM_METRIC_DEFAULTS_ACTIVITY_ID,
    page: 1,
    pageSize: ACTIVITY_LOG_PAGE_SIZE,
  })
  const [fetchActivityLogPage] = useLazyGetTeamMetricDefaultsActivitiesQuery()
  const activityLog = useActivityLog({
    idOrKey: TEAM_METRIC_DEFAULTS_ACTIVITY_ID,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: 'team-metric-defaults-activity',
  })

  const content = () => {
    if (!defaultsQuery.data && loadFailed(defaultsQuery)) {
      return (
        <Card size="small">
          <LoadFailedAlert
            query={defaultsQuery}
            title="Failed to load the default team metric sets."
          />
        </Card>
      )
    }
    if (defaultsQuery.isLoading || !defaultsQuery.data) {
      return (
        <Card size="small">
          <Skeleton active paragraph={{ rows: 4 }} />
        </Card>
      )
    }
    return defaultsQuery.data.methodologies.map((set) => (
      <Card
        key={set.methodology}
        title={set.methodology}
        size="small"
        extra={
          set.isCustomized ? (
            <Tag color="processing">Customized</Tag>
          ) : (
            <Tag>Wayd&apos;s default</Tag>
          )
        }
      >
        <MethodologyMetricSetEditor set={set} canUpdate={canUpdate} />
      </Card>
    ))
  }

  return (
    <div className="page-gutters">
      <PageTitle
        title="Team Metrics"
        subtitle="The metrics a team shows, and their order, until it saves a set of its own: one default set per methodology."
      />
      <Flex vertical gap="middle">
        {content()}
        <Card
          title="Activity"
          size="small"
          extra={<ActivityLogExportButton activityLog={activityLog} />}
        >
          <ActivityLogTimeline
            {...activityLog.timelineProps}
            emptyDescription="No changes yet. Until the first save, every methodology shows the set Wayd ships."
          />
        </Card>
      </Flex>
    </div>
  )
}

export default authorizePage(
  TeamMetricsSettingsPage,
  'Permission',
  'Permissions.SystemSettings.View',
)
