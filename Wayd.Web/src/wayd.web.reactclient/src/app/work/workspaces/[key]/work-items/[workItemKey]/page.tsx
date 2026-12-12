'use client'

import { useDocumentTitle, useFeatureFlag } from '@/src/hooks'
import { WorkItemForecastReport } from '@/src/components/common/forecasting'
import {
  useGetChildWorkItemsQuery,
  useGetWorkItemQuery,
} from '@/src/store/features/work-management/workspace-api'
import { notFound, usePathname, useRouter } from 'next/navigation'
import { Suspense, use, useState } from 'react'
import WorkItemDetailsLoading from './loading'
import { PageActions } from '@/src/components/common'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import { Button, MenuProps, Result, Tag } from 'antd'
import { authorizePage } from '@/src/components/hoc'
import ExternalIconLink from '@/src/components/common/external-icon-link'
import { WorkItemsGrid } from '@/src/components/common/work'
import WorkItemDependencies from './work-item-dependencies'
import WorkItemFacts from './_components/work-item-facts'
import WorkItemOverview from './_components/work-item-overview'
import WorkItemDescription from './_components/work-item-description'
import WorkItemIntakeRequests from './_components/work-item-intake-requests'
import useAuth from '@/src/components/contexts/auth'
import type { ItemType } from 'antd/es/menu/interface'
import EditWorkItemProjectForm from '@/src/app/work/workspaces/_components/edit-workitem-project-form'
import { WorkItemDetailsDto } from '@/src/services/api/wayd.schemas'
import { WorkTypeTier } from '@/src/components/types'
import { toApiResponseError } from '@/src/utils'

enum WorkItemSections {
  Overview = 'overview',
  Description = 'description',
  WorkItems = 'work-items',
  Dependencies = 'dependencies',
  Requests = 'requests',
  Forecast = 'forecast',
}

// Only backlog and portfolio work items have a forecast: other tiers are not
// on a team's backlog, so the API reports them as not forecastable.
const getReports = (
  workItem: WorkItemDetailsDto,
  forecastingEnabled: boolean,
): RecordSection[] =>
  forecastingEnabled &&
  (workItem.type.tier.id === WorkTypeTier.Portfolio ||
    workItem.type.tier.id === WorkTypeTier.Requirement)
    ? [{ id: WorkItemSections.Forecast, label: 'Forecast' }]
    : []

// Overview is unconditional: it is the default section, so a record where it
// disappeared would open on whatever happened to be next.
const getSections = (
  workItem: WorkItemDetailsDto,
  demandManagementEnabled: boolean,
): RecordSection[] => [
  { id: WorkItemSections.Overview, label: 'Overview' },
  { id: WorkItemSections.Description, label: 'Description' },
  ...(workItem.type.tier.id === WorkTypeTier.Portfolio
    ? [{ id: WorkItemSections.WorkItems, label: 'Child Work Items' }]
    : []),
  { id: WorkItemSections.Dependencies, label: 'Dependencies' },
  ...(demandManagementEnabled
    ? [{ id: WorkItemSections.Requests, label: 'Requests' }]
    : []),
]

const WorkItemDetailsPage = (props: {
  params: Promise<{ key: string; workItemKey: string }>
}) => {
  const { key, workItemKey } = use(props.params)

  const upperWorkspaceKey = key.toUpperCase()
  const upperWorkItemKey = workItemKey.toUpperCase()

  useDocumentTitle(`${upperWorkItemKey} - Work Item Details`)

  const [openEditWorkItemProjectForm, setOpenEditWorkItemProjectForm] =
    useState<boolean>(false)

  const router = useRouter()
  const pathname = usePathname()

  const { isEnabled: forecastingEnabled } = useFeatureFlag(
    'delivery-forecasting',
  )
  const { isEnabled: demandManagementEnabled } =
    useFeatureFlag('demand-management')

  const { hasPermissionClaim } = useAuth()
  const canManageProjectWorkItems = hasPermissionClaim(
    'Permissions.Projects.ManageProjectWorkItems',
  )

  const {
    data: workItemData,
    error,
    isLoading,
    refetch,
  } = useGetWorkItemQuery({
    idOrKey: upperWorkspaceKey,
    workItemKey: upperWorkItemKey,
  })

  const childWorkItemsQuery = useGetChildWorkItemsQuery(
    {
      idOrKey: upperWorkspaceKey,
      workItemKey: upperWorkItemKey,
    },
    { skip: !workItemData },
  )

  if (isLoading) {
    return <WorkItemDetailsLoading />
  }

  if (!workItemData) {
    // Only a 404 means the work item is not there; any other failure can be retried.
    if (error && toApiResponseError(error)?.status !== 404) {
      return (
        <Result
          status="error"
          title="Failed to load the work item"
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

  const actionsMenuItems: MenuProps['items'] = (() => {
    const items: ItemType[] = []

    if (
      canManageProjectWorkItems &&
      workItemData.type.tier.id === WorkTypeTier.Portfolio
    ) {
      items.push({
        key: 'edit-project',
        label: 'Edit Project',
        onClick: () => setOpenEditWorkItemProjectForm(true),
      })
    }

    return items
  })()

  // Overview's metric tiles link through to the section each one summarises.
  const goToSection = (sectionId: string) =>
    router.replace(`${pathname}?section=${sectionId}`, { scroll: false })

  const renderSection = (section: string) => {
    switch (section as WorkItemSections) {
      case WorkItemSections.WorkItems:
        return (
          <WorkItemsGrid
            workItems={childWorkItemsQuery.data ?? []}
            isLoading={childWorkItemsQuery.isLoading}
            refetch={childWorkItemsQuery.refetch}
            hideParentColumn={true}
            persistStateKey="work-item-children"
          />
        )
      case WorkItemSections.Description:
        return <WorkItemDescription workItem={workItemData} />
      case WorkItemSections.Dependencies:
        return <WorkItemDependencies workItem={workItemData} />
      case WorkItemSections.Requests:
        return demandManagementEnabled ? (
          <WorkItemIntakeRequests workItemId={workItemData.id} />
        ) : null
      case WorkItemSections.Forecast:
        return (
          <WorkItemForecastReport
            workspaceKey={upperWorkspaceKey}
            workItemKey={upperWorkItemKey}
          />
        )
      default:
        return (
          <WorkItemOverview
            workItem={workItemData}
            childWorkItems={childWorkItemsQuery.data ?? []}
            childWorkItemsLoading={childWorkItemsQuery.isLoading}
            sectionIds={{
              workItems: WorkItemSections.WorkItems,
              dependencies: WorkItemSections.Dependencies,
            }}
            onNavigateToSection={goToSection}
          />
        )
    }
  }

  return (
    <>
      <RecordLayout
        sections={getSections(workItemData, demandManagementEnabled)}
        reports={getReports(workItemData, forecastingEnabled)}
        defaultSection={WorkItemSections.Overview}
        record={{
          name: (
            <ExternalIconLink
              content={workItemData.title}
              url={workItemData.sourceLink?.url}
              tooltip={`Open in ${workItemData.sourceLink?.systemName ?? 'external system'}`}
            />
          ),
          recordKey: workItemData.key,
          // The parent joins the trail so the hierarchy is walkable from the
          // bar. It is also in the facts panel, which is closed by default.
          parent: [
            {
              label: upperWorkspaceKey,
              href: `/work/workspaces/${upperWorkspaceKey}`,
            },
            ...(workItemData.parent
              ? [
                  {
                    label: workItemData.parent.key,
                    href: `/work/workspaces/${workItemData.parent.workspaceKey}/work-items/${workItemData.parent.key}`,
                  },
                ]
              : []),
          ],
          subtitle: `${workItemData.type.name ?? 'Work Item'} Details`,
          tags: <Tag>{workItemData.status}</Tag>,
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        facts={<WorkItemFacts workItem={workItemData} />}
      >
        {(section) => renderSection(section)}
      </RecordLayout>

      {openEditWorkItemProjectForm && (
        <EditWorkItemProjectForm
          workItemId={workItemData.id}
          workItemKey={workItemData.key}
          workspaceId={workItemData.workspace.id}
          hasParent={!!workItemData.parent}
          onFormCancel={() => setOpenEditWorkItemProjectForm(false)}
          onFormComplete={() => {
            setOpenEditWorkItemProjectForm(false)
            childWorkItemsQuery.refetch()
          }}
        />
      )}
    </>
  )
}

// useSearchParams suspends a prerendered route up to the nearest boundary. In
// development routes render on demand, so a missing one only fails the
// production build.
const WorkItemDetailsPageWithSuspense = (props: {
  params: Promise<{ key: string; workItemKey: string }>
}) => (
  <Suspense fallback={<WorkItemDetailsLoading />}>
    <WorkItemDetailsPage {...props} />
  </Suspense>
)

const WorkItemDetailsPageWithAuthorization = authorizePage(
  WorkItemDetailsPageWithSuspense,
  'Permission',
  'Permissions.WorkItems.View',
)

export default WorkItemDetailsPageWithAuthorization
