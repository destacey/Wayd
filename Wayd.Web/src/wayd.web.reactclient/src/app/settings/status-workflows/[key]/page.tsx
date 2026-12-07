'use client'

import { LoadFailedAlert, PageActions } from '@/src/components/common'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks/use-document-title'
import {
  useGetStatusWorkflowActivitiesQuery,
  useGetStatusWorkflowQuery,
  useLazyGetStatusWorkflowActivitiesQuery,
} from '@/src/store/features/common/status-workflows-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { toApiResponseError } from '@/src/utils'
import { Button, Result, Skeleton } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import dynamic from 'next/dynamic'
import { notFound, useSearchParams } from 'next/navigation'
import { use, useState } from 'react'
import ArchiveStatusWorkflowForm from '../_components/archive-status-workflow-form'
import CloneStatusWorkflowForm from '../_components/clone-status-workflow-form'
import EditStatusWorkflowForm from '../_components/edit-status-workflow-form'
import PublishStatusWorkflowForm from '../_components/publish-status-workflow-form'
import WorkflowStatusesList from '../_components/workflow-statuses-list'
import WorkflowTransitionsEditor from '../_components/workflow-transitions-editor'
import StatusWorkflowDetailsLoading from './loading'
import { StatusWorkflowFacts } from './_components'

// Loaded on demand: React Flow and its stylesheet are only needed once the section is open.
const WaydWorkflowDiagram = dynamic(
  () =>
    import('@/src/components/common/status-workflows/wayd-workflow-diagram'),
  { ssr: false, loading: () => <Skeleton active paragraph={{ rows: 6 }} /> },
)

enum StatusWorkflowSections {
  Statuses = 'statuses',
  Transitions = 'transitions',
  Diagram = 'diagram',
  Activities = 'activities',
}

/** The dialogs this record can open. One value, not one boolean each. */
type DialogId = 'edit' | 'clone' | 'publish' | 'archive'

const StatusWorkflowDetailsPage = (props: {
  params: Promise<{ key: string }>
}) => {
  const { key } = use(props.params)

  const [dialog, setDialog] = useState<DialogId | null>(null)

  const {
    data: statusWorkflow,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetStatusWorkflowQuery(key)

  // The active section lives in the URL (?section=), owned by RecordLayout. Read
  // here to hold the activity query back until its section is open, and because
  // sectionActions renders for whichever section that is.
  const searchParams = useSearchParams()
  const activeSection =
    searchParams.get('section') ?? StatusWorkflowSections.Statuses

  const activitiesQuery = useGetStatusWorkflowActivitiesQuery(
    {
      idOrKey: statusWorkflow?.id ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    {
      skip:
        !statusWorkflow?.id ||
        activeSection !== StatusWorkflowSections.Activities,
    },
  )
  const [fetchActivityLogPage] = useLazyGetStatusWorkflowActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: statusWorkflow?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `status-workflow-${statusWorkflow?.key ?? key}-activity`,
  })

  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.StatusWorkflows.Update')
  // Archiving retires a workflow, so the API gates it on Delete rather than Update.
  const canDelete = hasPermissionClaim('Permissions.StatusWorkflows.Delete')
  const canCreate = hasPermissionClaim('Permissions.StatusWorkflows.Create')

  useDocumentTitle(
    statusWorkflow
      ? `${statusWorkflow.name} - Status Workflow Details`
      : 'Status Workflow Details',
  )

  // Each action needs the permission claim *and* the record's own verdict: a
  // system workflow, or one already published, is not editable no matter who
  // is asking, and only the record knows that.
  const actionsMenuItems: ItemType[] = (() => {
    if (!statusWorkflow) return []

    const items: ItemType[] = []

    if (canUpdate && statusWorkflow.canEdit) {
      items.push({
        key: 'edit',
        label: 'Edit',
        onClick: () => setDialog('edit'),
      })
    }
    if (canCreate) {
      items.push({
        key: 'clone',
        label: 'Clone',
        onClick: () => setDialog('clone'),
      })
    }

    const stateItems: ItemType[] = []
    // Offered on any editable draft, not only a publishable one: the dialog is
    // where a draft missing a required alias is told which, with Publish
    // disabled. Nothing else on the page says why a draft cannot be published.
    if (canUpdate && statusWorkflow.canEdit) {
      stateItems.push({
        key: 'publish',
        label: 'Publish',
        onClick: () => setDialog('publish'),
      })
    }
    if (canDelete && statusWorkflow.canArchive) {
      stateItems.push({
        key: 'archive',
        label: 'Archive',
        onClick: () => setDialog('archive'),
      })
    }

    if (stateItems.length > 0) {
      if (items.length > 0) {
        items.push({ key: 'state-divider', type: 'divider' })
      }
      items.push(...stateItems)
    }

    return items
  })()

  const closeDialog = (changed: boolean) => {
    setDialog(null)
    if (changed) refetch()
  }

  const sections: RecordSection[] = [
    {
      id: StatusWorkflowSections.Statuses,
      label: 'Statuses',
      count: statusWorkflow?.statuses?.length,
    },
    { id: StatusWorkflowSections.Transitions, label: 'Transitions' },
    { id: StatusWorkflowSections.Diagram, label: 'Diagram' },
    { id: StatusWorkflowSections.Activities, label: 'Activity' },
  ]

  const renderSection = (section: string) => {
    switch (section as StatusWorkflowSections) {
      case StatusWorkflowSections.Activities:
        return <ActivityLogTimeline {...activityLog.timelineProps} />
      case StatusWorkflowSections.Transitions:
        return (
          <WorkflowTransitionsEditor
            statusWorkflow={statusWorkflow!}
            canUpdate={canUpdate}
          />
        )
      case StatusWorkflowSections.Diagram:
        // Shows the moves an action makes that the workflow refuses: reviewing a workflow is the time
        // to see what it switches off.
        return (
          <WaydWorkflowDiagram workflow={statusWorkflow!} showOmittedMoves />
        )
      case StatusWorkflowSections.Statuses:
        return (
          <WorkflowStatusesList
            statusWorkflow={statusWorkflow!}
            canUpdate={canUpdate}
            loadData={refetch}
          />
        )
      default:
        return null
    }
  }

  if (toApiResponseError(error)?.status === 404) {
    return notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <StatusWorkflowDetailsLoading />
  }

  // A failed refetch keeps the workflow on screen, under the banner below.
  if (!statusWorkflow && error) {
    if (isFetching) return <StatusWorkflowDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the status workflow"
        subTitle="Something went wrong fetching this status workflow."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!statusWorkflow) {
    return <StatusWorkflowDetailsLoading />
  }

  return (
    <>
      {error !== undefined && (
        <LoadFailedAlert
          query={{ error, isFetching, refetch }}
          title="The status workflow could not be refreshed, so what is shown may be out of date."
        />
      )}
      <RecordLayout
        sections={sections}
        defaultSection={StatusWorkflowSections.Statuses}
        record={{
          name: statusWorkflow.name,
          recordKey: String(statusWorkflow.key),
          parent: {
            label: 'Status Workflows',
            href: '/settings/status-workflows',
          },
          subtitle: 'Status Workflow Details',
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        facts={<StatusWorkflowFacts statusWorkflow={statusWorkflow} />}
        sectionActions={
          activeSection === StatusWorkflowSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
      >
        {(section) => renderSection(section)}
      </RecordLayout>

      {dialog === 'edit' && (
        <EditStatusWorkflowForm
          statusWorkflow={statusWorkflow}
          onFormComplete={() => closeDialog(true)}
          onFormCancel={() => closeDialog(false)}
        />
      )}
      {dialog === 'clone' && (
        <CloneStatusWorkflowForm
          statusWorkflow={statusWorkflow}
          onFormComplete={() => closeDialog(true)}
          onFormCancel={() => closeDialog(false)}
        />
      )}
      {dialog === 'publish' && (
        <PublishStatusWorkflowForm
          statusWorkflow={statusWorkflow}
          onFormComplete={() => closeDialog(true)}
          onFormCancel={() => closeDialog(false)}
        />
      )}
      {dialog === 'archive' && (
        <ArchiveStatusWorkflowForm
          statusWorkflow={statusWorkflow}
          onFormComplete={() => closeDialog(true)}
          onFormCancel={() => closeDialog(false)}
        />
      )}
    </>
  )
}

const StatusWorkflowDetailsPageWithAuthorization = authorizePage(
  StatusWorkflowDetailsPage,
  'Permission',
  'Permissions.StatusWorkflows.View',
)

export default StatusWorkflowDetailsPageWithAuthorization
