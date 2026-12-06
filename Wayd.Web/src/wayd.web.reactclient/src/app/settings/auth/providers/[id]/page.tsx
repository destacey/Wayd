'use client'

import { PageActions } from '@/src/components/common'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetOidcProviderActivitiesQuery,
  useGetOidcProviderQuery,
  useLazyGetOidcProviderActivitiesQuery,
} from '@/src/store/features/user-management/oidc-providers-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { Button, Result, Tag } from 'antd'
import { toApiResponseError } from '@/src/utils'
import type { ItemType } from 'antd/es/menu/interface'
import { notFound, useRouter, useSearchParams } from 'next/navigation'
import { use, useState } from 'react'
import {
  ActiveTenantMigrations,
  DeleteOidcProviderForm,
  EditOidcProviderForm,
  OidcProviderDetails,
  StageTenantMigrationForm,
} from '../_components'
import OidcProviderDetailsLoading from './loading'
import getTenantMigrationAccess from './_components/tenant-migration-access'

enum ProviderSections {
  Overview = 'overview',
  ActiveMigrations = 'active-migrations',
  Activities = 'activities',
}

/** The dialogs this record can open. One value, not one boolean each. */
type DialogId = 'edit' | 'delete' | 'stage-migration'

const OidcProviderDetailsPage = (props: {
  params: Promise<{ id: string }>
}) => {
  const { id } = use(props.params)
  const router = useRouter()

  const [dialog, setDialog] = useState<DialogId | null>(null)

  const {
    data: provider,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetOidcProviderQuery(id)

  const searchParams = useSearchParams()
  const activeSection = searchParams.get('section') ?? ProviderSections.Overview

  const activitiesQuery = useGetOidcProviderActivitiesQuery(
    {
      idOrKey: provider?.id ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    {
      skip: !provider?.id || activeSection !== ProviderSections.Activities,
    },
  )
  const [fetchActivityLogPage] = useLazyGetOidcProviderActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: provider?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `identity-provider-${id}-activity`,
  })

  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.OidcProviders.Update')
  const canDelete = hasPermissionClaim('Permissions.OidcProviders.Delete')
  const canViewUsers = hasPermissionClaim('Permissions.Users.View')
  const canStageMigration = hasPermissionClaim('Permissions.Users.Update')

  const { canMigrateUsers, showActiveMigrations } = getTenantMigrationAccess({
    provider,
    canViewUsers,
    canStageMigration,
  })

  useDocumentTitle(
    provider
      ? `${provider.displayName} - Identity Provider`
      : 'Identity Provider',
  )

  const actionsMenuItems: ItemType[] = (() => {
    if (!provider) return []

    const items: ItemType[] = []
    if (canUpdate) {
      items.push({
        key: 'edit',
        label: 'Edit',
        onClick: () => setDialog('edit'),
      })
    }
    if (canMigrateUsers) {
      items.push({
        key: 'migrate-tenant',
        label: 'Migrate Users to New Tenant',
        onClick: () => setDialog('stage-migration'),
      })
    }
    if (canDelete) {
      items.push({
        key: 'delete',
        label: 'Delete',
        danger: true,
        onClick: () => setDialog('delete'),
      })
    }
    return items
  })()

  // Active Migrations exists only for a multi-tenant Entra provider the viewer
  // can see users on.
  const sections: RecordSection[] = [
    { id: ProviderSections.Overview, label: 'Overview' },
    ...(showActiveMigrations
      ? [
          {
            id: ProviderSections.ActiveMigrations,
            label: 'Active Migrations',
          },
        ]
      : []),
    { id: ProviderSections.Activities, label: 'Activity' },
  ]

  if (toApiResponseError(error)?.status === 404) {
    return notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <OidcProviderDetailsLoading />
  }

  // A failed refetch counts too: the page would otherwise go on showing the
  // provider as it was, and Migrate Users would offer its old tenants.
  if (error) {
    if (isFetching) return <OidcProviderDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the identity provider"
        subTitle="Something went wrong fetching this identity provider."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!provider) {
    return <OidcProviderDetailsLoading />
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={ProviderSections.Overview}
        record={{
          name: provider.displayName,
          parent: {
            label: 'Identity Providers',
            href: '/settings/auth/providers',
          },
          subtitle: 'Identity Provider',
          tags: provider.isEnabled ? (
            <Tag color="success">Enabled</Tag>
          ) : (
            <Tag color="default">Disabled</Tag>
          ),
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        sectionActions={
          activeSection === ProviderSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
      >
        {(section) => {
          switch (section) {
            case ProviderSections.ActiveMigrations:
              return <ActiveTenantMigrations providerId={provider.id} />
            case ProviderSections.Activities:
              return <ActivityLogTimeline {...activityLog.timelineProps} />
            default:
              return <OidcProviderDetails provider={provider} />
          }
        }}
      </RecordLayout>

      {dialog === 'edit' && (
        <EditOidcProviderForm
          providerId={provider.id}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'delete' && (
        <DeleteOidcProviderForm
          provider={provider}
          onFormComplete={() => {
            setDialog(null)
            router.push('/settings/auth/providers')
          }}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'stage-migration' && (
        <StageTenantMigrationForm
          providerId={provider.id}
          allowedTenantIds={provider.allowedTenantIds ?? []}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
    </>
  )
}

const OidcProviderDetailsPageWithAuthorization = authorizePage(
  OidcProviderDetailsPage,
  'Permission',
  'Permissions.OidcProviders.View',
)

export default OidcProviderDetailsPageWithAuthorization
