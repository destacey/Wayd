'use client'

import { Card, Flex } from 'antd'
import PageTitle from '@/src/components/common/page-title'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import useAuth from '@/src/components/contexts/auth'
import { useDocumentTitle } from '@/src/hooks'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import {
  KPI_METRICS_SETTINGS_ACTIVITY_ID,
  useGetKpiMetricsSettingsActivitiesQuery,
  useGetKpiMetricsSettingsQuery,
  useLazyGetKpiMetricsSettingsActivitiesQuery,
} from '@/src/store/features/admin/system-settings-api'
import KpiMetricsSettingsForm from './_components/kpi-metrics-settings-form'

const KpiMetricsSettingsPage = () => {
  useDocumentTitle('KPI Metrics')

  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.SystemSettings.Update')

  const settingsQuery = useGetKpiMetricsSettingsQuery()

  const activitiesQuery = useGetKpiMetricsSettingsActivitiesQuery({
    idOrKey: KPI_METRICS_SETTINGS_ACTIVITY_ID,
    page: 1,
    pageSize: ACTIVITY_LOG_PAGE_SIZE,
  })
  const [fetchActivityLogPage] = useLazyGetKpiMetricsSettingsActivitiesQuery()
  const activityLog = useActivityLog({
    idOrKey: KPI_METRICS_SETTINGS_ACTIVITY_ID,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: 'kpi-metrics-settings-activity',
  })

  return (
    <div className="page-gutters">
      <PageTitle
        title="KPI Metrics"
        subtitle="How long a value Wayd computes for a KPI stays provisional before it is settled."
      />
      <Flex vertical gap="middle">
        <Card title="Settling" size="small">
          {!settingsQuery.data && loadFailed(settingsQuery) ? (
            <LoadFailedAlert
              query={settingsQuery}
              title="Failed to load the KPI metrics settings."
            />
          ) : (
            <KpiMetricsSettingsForm
              settings={settingsQuery.data}
              isLoading={settingsQuery.isLoading}
              canUpdate={canUpdate}
            />
          )}
        </Card>
        <Card
          title="Activity"
          size="small"
          extra={<ActivityLogExportButton activityLog={activityLog} />}
        >
          <ActivityLogTimeline
            {...activityLog.timelineProps}
            emptyDescription="No changes yet. Until the first save, the default above is in effect."
          />
        </Card>
      </Flex>
    </div>
  )
}

export default requireFeatureFlag(
  authorizePage(
    KpiMetricsSettingsPage,
    'Permission',
    'Permissions.SystemSettings.View',
  ),
  'kpis',
)
