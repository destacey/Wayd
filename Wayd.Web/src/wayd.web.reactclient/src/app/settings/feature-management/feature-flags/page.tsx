'use client'

import { Empty, Flex, Input, Skeleton } from 'antd'
import { SearchOutlined } from '@ant-design/icons'
import { useState } from 'react'
import PageTitle from '@/src/components/common/page-title'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { authorizePage } from '@/src/components/hoc'
import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import { useDocumentTitle } from '@/src/hooks'
import type { FeatureFlagDto } from '@/src/services/api/wayd.schemas'
import {
  useGetFeatureFlagModulesQuery,
  useGetFeatureFlagsQuery,
  useToggleFeatureFlagMutation,
} from '@/src/store/features/admin/feature-flags-api'
import { apiErrorMessage } from '@/src/utils'
import FeatureFlagModuleCard from './_components/feature-flag-module-card'
import { groupFeatureFlags } from './_components/group-feature-flags'

const FeatureFlagsPage = () => {
  useDocumentTitle('Feature Flags')
  const [search, setSearch] = useState('')
  const messageApi = useMessage()

  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.FeatureFlags.Update')

  const flagsQuery = useGetFeatureFlagsQuery()
  const modulesQuery = useGetFeatureFlagModulesQuery()
  const flags = flagsQuery.data ?? []
  const modules = modulesQuery.data ?? []

  // One Retry for both loads, refetching whichever failed.
  const failedQueries = [flagsQuery, modulesQuery].filter(
    (query) => !query.data && loadFailed(query),
  )
  const loads = {
    error: failedQueries[0]?.error,
    isFetching: failedQueries.some((query) => query.isFetching),
    refetch: () => failedQueries.forEach((query) => query.refetch()),
  }
  const [toggleFeatureFlag] = useToggleFeatureFlagMutation()

  const groups = groupFeatureFlags(modules, flags, search)

  const handleToggle = async (flag: FeatureFlagDto, isEnabled: boolean) => {
    try {
      await toggleFeatureFlag({ id: flag.id, isEnabled }).unwrap()
      messageApi.success(
        `${flag.displayName} turned ${isEnabled ? 'on' : 'off'}.`,
      )
    } catch (error) {
      messageApi.error(
        apiErrorMessage(
          error,
          `Could not turn ${flag.displayName} ${isEnabled ? 'on' : 'off'}.`,
        ),
      )
    }
  }

  return (
    <div className="page-gutters">
      <PageTitle
        title="Feature Flags"
        subtitle="Turn features on or off for everyone in your organization. Changes take effect right away."
        actions={
          <Input
            allowClear
            placeholder="Search feature flags"
            aria-label="Search feature flags"
            prefix={<SearchOutlined />}
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            style={{ width: '100%', maxWidth: 300 }}
          />
        }
      />
      {loadFailed(loads) ? (
        <LoadFailedAlert
          query={loads}
          title="Failed to load the feature flags."
        />
      ) : flagsQuery.isLoading || modulesQuery.isLoading ? (
        <Skeleton active />
      ) : groups.length === 0 ? (
        <Empty
          description={
            search ? 'No feature flags match your search.' : 'No feature flags.'
          }
        />
      ) : (
        <Flex vertical gap="middle">
          {groups.map((group) => (
            <FeatureFlagModuleCard
              key={group.module.code}
              group={group}
              canUpdate={canUpdate}
              onToggle={handleToggle}
            />
          ))}
        </Flex>
      )}
    </div>
  )
}

export default authorizePage(
  FeatureFlagsPage,
  'Permission',
  'Permissions.FeatureFlags.View',
)
