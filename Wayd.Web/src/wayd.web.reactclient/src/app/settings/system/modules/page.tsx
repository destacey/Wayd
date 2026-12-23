'use client'

import { Card, Flex, Segmented, Skeleton } from 'antd'
import { useState } from 'react'
import PageTitle from '@/src/components/common/page-title'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { authorizePage } from '@/src/components/hoc'
import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import { useDocumentTitle } from '@/src/hooks'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import type { ModuleDto } from '@/src/services/api/wayd.schemas'
import {
  useGetModuleActivitiesQuery,
  useGetModulesQuery,
  useLazyGetModuleActivitiesQuery,
  useSetModuleStateMutation,
} from '@/src/store/features/admin/modules-api'
import { apiErrorMessage } from '@/src/utils'
import ModuleCard from './_components/module-card'

const ModulesPage = () => {
  useDocumentTitle('Modules')
  const messageApi = useMessage()

  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.FeatureFlags.Update')

  const modulesQuery = useGetModulesQuery()
  const modules = modulesQuery.data ?? []
  const [setModuleState] = useSetModuleStateMutation()
  const [saving, setSaving] = useState<string>()

  const [activityModule, setActivityModule] = useState<string>()
  const selectedActivityModule = activityModule ?? modules[0]?.name
  const activitiesQuery = useGetModuleActivitiesQuery(
    {
      idOrKey: selectedActivityModule ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    { skip: !selectedActivityModule },
  )
  const [fetchActivityLogPage] = useLazyGetModuleActivitiesQuery()
  const activityLog = useActivityLog({
    idOrKey: selectedActivityModule,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `module-${selectedActivityModule}-activity`,
  })

  const handleChange = async (module: ModuleDto, isEnabled: boolean) => {
    setSaving(module.name)
    try {
      await setModuleState({ name: module.name, isEnabled }).unwrap()
      messageApi.success(
        `${module.displayName} turned ${isEnabled ? 'on' : 'off'}.`,
      )
    } catch (error) {
      // A refusal can mean another administrator changed a module since this
      // page loaded, and the mutation refetches nothing when it is refused.
      modulesQuery.refetch()
      messageApi.error(
        apiErrorMessage(
          error,
          `Could not turn ${module.displayName} ${isEnabled ? 'on' : 'off'}.`,
        ),
      )
    } finally {
      setSaving(undefined)
    }
  }

  return (
    <div className="page-gutters">
      <PageTitle
        title="Modules"
        subtitle="Turn whole parts of Wayd on or off for everyone. A module that is off disappears from menus, pages, the API and the MCP server, and stops its imports and jobs; its data is kept."
      />
      {!modulesQuery.data && loadFailed(modulesQuery) ? (
        <LoadFailedAlert
          query={modulesQuery}
          title="Failed to load the modules."
        />
      ) : modulesQuery.isLoading ? (
        <Skeleton active />
      ) : (
        <Flex vertical gap="middle">
          {modules.map((module) => (
            <ModuleCard
              key={module.name}
              module={module}
              canUpdate={canUpdate}
              isSaving={saving === module.name}
              onChange={handleChange}
            />
          ))}
          {modules.length > 0 && (
            <Card
              title="Activity"
              size="small"
              extra={
                <Flex gap="small" align="center">
                  <Segmented
                    size="small"
                    value={selectedActivityModule}
                    onChange={(value) => setActivityModule(String(value))}
                    options={modules.map((m) => ({
                      label: m.displayName,
                      value: m.name,
                    }))}
                  />
                  <ActivityLogExportButton activityLog={activityLog} />
                </Flex>
              }
            >
              <ActivityLogTimeline
                {...activityLog.timelineProps}
                emptyDescription="No changes yet."
              />
            </Card>
          )}
        </Flex>
      )}
    </div>
  )
}

export default authorizePage(
  ModulesPage,
  'Permission',
  'Permissions.FeatureFlags.View',
)
