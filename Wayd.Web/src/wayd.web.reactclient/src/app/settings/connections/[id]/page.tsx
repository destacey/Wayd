'use client'

import {
  LoadFailedAlert,
  loadFailed,
  PageActions,
} from '@/src/components/common'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks/use-document-title'
import { ConnectionDetailsDto } from '@/src/services/api/wayd.schemas'
import {
  useGetConnectionActivitiesQuery,
  useGetConnectionQuery,
  useLazyGetConnectionActivitiesQuery,
} from '@/src/store/features/app-integration/connections-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { ExportOutlined } from '@ant-design/icons'
import { Alert, Button, Result, Tag } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import Link from 'next/link'
import { notFound, useRouter, useSearchParams } from 'next/navigation'
import { use, useMemo, useState } from 'react'
import ConnectionActiveForm from '../_components/connection-active-form'
import DeleteConnectionForm from '../_components/delete-connection-form'
import EditConnectionForm from '../_components/edit-connection-form'
import {
  ConnectionActionContext,
  getDetailEntry,
} from './_components/detail-registry'
import ConnectionDetailsLoading from './loading'
import { toApiResponseError } from '@/src/utils/problem-details'

/** The connector's own configuration — every connector has one. */
const OVERVIEW_SECTION = 'overview'
const ACTIVITIES_SECTION = 'activities'

const IdentityWrapper = ({ children }: { children: React.ReactNode }) => (
  <>{children}</>
)

const ConnectionDetailsPage = (props: { params: Promise<{ id: string }> }) => {
  const { id } = use(props.params)
  useDocumentTitle('Connection Details')

  const [openEditConnectionForm, setOpenEditConnectionForm] = useState(false)
  const [openDeleteConnectionForm, setOpenDeleteConnectionForm] =
    useState(false)
  const [openActiveForm, setOpenActiveForm] = useState(false)
  const [extraActionItems, setExtraActionItems] = useState<ItemType[]>([])

  const router = useRouter()
  const { hasClaim } = useAuth()
  const canUpdateConnections = hasClaim(
    'Permission',
    'Permissions.Connections.Update',
  )
  const canDeleteConnections = hasClaim(
    'Permission',
    'Permissions.Connections.Delete',
  )

  const {
    data: connection,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetConnectionQuery(id)

  // A refetch that failed after a load, such as the one after a save. The page and any dialog open on it stay;
  // Edit is withdrawn, since the edit form starts from the connection as loaded and this copy may be stale.
  const refreshFailed = !!connection && loadFailed({ error })

  const searchParams = useSearchParams()
  const activeSection = searchParams.get('section') ?? OVERVIEW_SECTION

  const activitiesQuery = useGetConnectionActivitiesQuery(
    {
      idOrKey: connection?.id ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    {
      skip: !connection?.id || activeSection !== ACTIVITIES_SECTION,
    },
  )
  const [fetchActivityLogPage] = useLazyGetConnectionActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: connection?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `connection-${id}-activity`,
  })

  const entry = useMemo(() => getDetailEntry(connection), [connection])
  const externalUrl = entry?.getExternalUrl?.(connection!)

  const sections: RecordSection[] = [
    { id: OVERVIEW_SECTION, label: 'Overview' },
    ...(entry?.extraSections ?? []).map((s) => ({
      id: s.key,
      label: s.label,
    })),
    { id: ACTIVITIES_SECTION, label: 'Activity' },
  ]

  const onEditConnectionFormClosed = (wasSaved: boolean) => {
    setOpenEditConnectionForm(false)
    if (wasSaved) refetch()
  }

  const onDeleteConnectionFormClosed = (wasSaved: boolean) => {
    setOpenDeleteConnectionForm(false)
    if (wasSaved) router.push('/settings/connections')
  }

  const actionsMenuItems: ItemType[] = (() => {
    const items: ItemType[] = []
    if (canUpdateConnections) {
      if (!refreshFailed) {
        items.push({
          key: 'edit',
          label: 'Edit',
          onClick: () => setOpenEditConnectionForm(true),
        })
      }
      items.push({
        key: 'toggle-active',
        label: connection?.isActive ? 'Deactivate' : 'Activate',
        onClick: () => setOpenActiveForm(true),
      })
    }
    if (canDeleteConnections) {
      items.push({
        key: 'delete',
        label: 'Delete',
        onClick: () => setOpenDeleteConnectionForm(true),
      })
    }
    if (extraActionItems.length > 0) {
      if (canUpdateConnections || canDeleteConnections) {
        items.push({ key: 'divider', type: 'divider' })
      }
      items.push(...extraActionItems)
    }
    return items
  })()

  if (toApiResponseError(error)?.status === 404) {
    return notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <ConnectionDetailsLoading />
  }

  // Only with nothing loaded: a failed refetch keeps the page, below.
  if (!connection && error) {
    if (isFetching) return <ConnectionDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the connection"
        subTitle="Something went wrong fetching this connection."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!connection) {
    return <ConnectionDetailsLoading />
  }

  if (!entry) {
    // The backend returned a connector the frontend registry does not know —
    // usually a new connector type shipped on the API before its UI
    // registration landed. Surface that rather than rendering a blank page.
    return (
      <>
        <RecordLayout
          sections={[{ id: OVERVIEW_SECTION, label: 'Overview' }]}
          defaultSection={OVERVIEW_SECTION}
          record={{
            name: connection.name,
            parent: { label: 'Connections', href: '/settings/connections' },
            subtitle: 'Connection Details',
          }}
        >
          {() => (
            <Alert
              type="warning"
              showIcon
              title={`The "${connection.connector?.name}" connector type is not supported by this version of the UI.`}
              description="The connection exists on the server but the frontend doesn't know how to render its details. Update the app, or ask an administrator if this is unexpected."
            />
          )}
        </RecordLayout>
      </>
    )
  }

  const renderSection = (section: string) => {
    if (section === OVERVIEW_SECTION) {
      const DetailsView = entry.Details
      return <DetailsView connection={connection} />
    }
    if (section === ACTIVITIES_SECTION) {
      return <ActivityLogTimeline {...activityLog.timelineProps} />
    }
    const extra = entry.extraSections?.find((s) => s.key === section)
    return extra?.render(connection) ?? null
  }

  const Wrapper = entry.Wrapper ?? IdentityWrapper
  const EditForm = entry.EditForm ?? EditConnectionForm
  const ExtraActions = entry.ExtraActions

  const actionCtx: ConnectionActionContext = {
    connectionId: id,
    connection: connection as ConnectionDetailsDto,
    reload: refetch,
    canUpdate: canUpdateConnections,
  }

  return (
    <>
      {/*
        Outside RecordLayout: ExtraActions renders nothing and exists only to
        push menu items up via setItems, so mounting it inside a section would
        tie the connector's actions to whichever section happened to be open.
      */}
      {ExtraActions && (
        <ExtraActions ctx={actionCtx} setItems={setExtraActionItems} />
      )}
      {refreshFailed && (
        <LoadFailedAlert
          query={{ error, isFetching, refetch }}
          title="The connection could not be refreshed, so what is shown may be out of date."
        />
      )}
      <Wrapper connection={connection} reload={refetch}>
        <RecordLayout
          sections={sections}
          defaultSection={OVERVIEW_SECTION}
          record={{
            name: connection.name,
            parent: { label: 'Connections', href: '/settings/connections' },
            subtitle: 'Connection Details',
            tags: (
              <>
                <Tag color={connection.isActive ? 'success' : 'default'}>
                  {connection.isActive ? 'Active' : 'Inactive'}
                </Tag>
                {externalUrl && (
                  <Link
                    href={externalUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    title={`Open in ${connection.connector?.name}`}
                  >
                    <ExportOutlined />
                  </Link>
                )}
              </>
            ),
            actions:
              actionsMenuItems.length > 0 ? (
                <PageActions actionItems={actionsMenuItems} />
              ) : undefined,
          }}
          sectionActions={
            activeSection === ACTIVITIES_SECTION ? (
              <ActivityLogExportButton activityLog={activityLog} />
            ) : undefined
          }
        >
          {(section) => renderSection(section)}
        </RecordLayout>
      </Wrapper>
      {openEditConnectionForm && (
        <EditForm
          id={connection.id}
          connection={connection}
          onFormUpdate={() => onEditConnectionFormClosed(true)}
          onFormCancel={() => onEditConnectionFormClosed(false)}
        />
      )}
      {openActiveForm && (
        <ConnectionActiveForm
          connectionId={connection.id}
          connectionName={connection.name}
          isActive={connection.isActive}
          onFormComplete={() => setOpenActiveForm(false)}
          onFormCancel={() => setOpenActiveForm(false)}
        />
      )}
      {openDeleteConnectionForm && (
        <DeleteConnectionForm
          connection={connection}
          onFormSave={() => onDeleteConnectionFormClosed(true)}
          onFormCancel={() => onDeleteConnectionFormClosed(false)}
        />
      )}
    </>
  )
}

const PageWithAuthorization = authorizePage(
  ConnectionDetailsPage,
  'Permission',
  'Permissions.Connections.View',
)

export default PageWithAuthorization
