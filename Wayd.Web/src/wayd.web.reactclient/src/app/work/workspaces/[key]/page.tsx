'use client'

import { InactiveTag, PageActions } from '@/src/components/common'
import ExternalIconLink from '@/src/components/common/external-icon-link'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetWorkItemsQuery,
  useGetWorkspaceQuery,
} from '@/src/store/features/work-management/workspace-api'
import { Button, Result, Spin } from 'antd'
import { notFound } from 'next/navigation'
import type { ItemType } from 'antd/es/menu/interface'
import { Suspense, use, useEffect, useState } from 'react'
import WorkspaceDetailsLoading from './loading'
import WorkspaceFacts from './_components/workspace-facts'
import ReleaseWorkspaceForm from './_components/release-workspace-form'
import dynamic from 'next/dynamic'
import { useMessage } from '@/src/components/contexts/messaging'
import { apiErrorMessage, toApiResponseError } from '@/src/utils'

const WorkItemsGrid = dynamic(
  () => import('@/src/components/common/work/work-items-grid'),
  { ssr: false, loading: () => <Spin /> },
)

enum WorkspaceSections {
  WorkItems = 'work-items',
}

const WorkspaceDetailsPage = (props: { params: Promise<{ key: string }> }) => {
  const { key } = use(props.params)

  const workspaceKey = key.toUpperCase()

  useDocumentTitle('Workspace Details')

  const {
    data: workspaceData,
    isLoading,
    error,
    refetch,
  } = useGetWorkspaceQuery(workspaceKey)

  const workItemsQuery = useGetWorkItemsQuery(workspaceKey)

  const messageApi = useMessage()

  const { hasPermissionClaim } = useAuth()
  const canUpdateWorkspace = hasPermissionClaim('Permissions.Workspaces.Update')
  const [openReleaseForm, setOpenReleaseForm] = useState(false)

  useEffect(() => {
    // A workspace that failed to load shows its own error instead.
    if (workItemsQuery.error && !error) {
      messageApi.error(
        apiErrorMessage(workItemsQuery.error, 'Failed to load the work items.'),
      )
    }
  }, [workItemsQuery.error, error, messageApi])

  if (isLoading) {
    return <WorkspaceDetailsLoading />
  }

  if (!workspaceData) {
    // Only a 404 means the workspace is not there; any other failure can be retried.
    if (error && toApiResponseError(error)?.status !== 404) {
      return (
        <Result
          status="error"
          title="Failed to load the workspace"
          extra={
            <Button type="primary" onClick={() => refetch()}>
              Retry
            </Button>
          }
        />
      )
    }
    return notFound()
  }

  // The workspace's own attributes moved into the facts panel, leaving work
  // items as the only section — so the rail is suppressed rather than holding
  // a single entry.
  const actionsMenuItems: ItemType[] =
    canUpdateWorkspace && workspaceData.ownership.name === 'Managed'
      ? [
          {
            key: 'release',
            label: 'Release to Wayd',
            onClick: () => setOpenReleaseForm(true),
          },
        ]
      : []

  const sections: RecordSection[] = [
    {
      id: WorkspaceSections.WorkItems,
      label: 'Work Items',
      count: workItemsQuery.data?.length,
    },
  ]

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={WorkspaceSections.WorkItems}
        record={{
          name: (
            <ExternalIconLink
              content={workspaceData.name}
              url={workspaceData.sourceLink?.url}
              tooltip={`Open in ${workspaceData.sourceLink?.systemName ?? 'external system'}`}
            />
          ),
          recordKey: workspaceData.key,
          parent: { label: 'Workspaces', href: '/work/workspaces' },
          subtitle: 'Workspace Details',
          tags: <InactiveTag isActive={workspaceData.isActive} />,
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        facts={<WorkspaceFacts workspace={workspaceData} />}
      >
        {() => (
          <WorkItemsGrid
            workItems={workItemsQuery.data ?? []}
            isLoading={workItemsQuery.isLoading}
            refetch={workItemsQuery.refetch}
            persistStateKey="workspace-work-items"
          />
        )}
      </RecordLayout>

      {openReleaseForm && (
        <ReleaseWorkspaceForm
          workspaceId={workspaceData.id}
          workspaceKey={workspaceData.key}
          workspaceName={workspaceData.name}
          onFormSave={() => setOpenReleaseForm(false)}
          onFormCancel={() => setOpenReleaseForm(false)}
        />
      )}
    </>
  )
}

// useSearchParams suspends a prerendered route up to the nearest boundary. In
// development routes render on demand, so a missing one only fails the
// production build.
const WorkspaceDetailsPageWithSuspense = (props: {
  params: Promise<{ key: string }>
}) => (
  <Suspense fallback={<WorkspaceDetailsLoading />}>
    <WorkspaceDetailsPage {...props} />
  </Suspense>
)

const WorkspaceDetailsPageWithAuthorization = authorizePage(
  WorkspaceDetailsPageWithSuspense,
  'Permission',
  'Permissions.Workspaces.View',
)

export default WorkspaceDetailsPageWithAuthorization
