'use client'

import { useEffect, useState } from 'react'
import {
  Button,
  Select,
  Table,
  Tag,
  Tooltip,
  Typography,
  Space,
  Spin,
  Alert,
} from 'antd'
import type { TableColumnsType, TableProps } from 'antd'
import { SyncOutlined } from '@ant-design/icons'
import {
  useGetSyncRunsQuery,
  useGetSyncRunQuery,
  useRunSyncMutation,
} from '@/src/store/features/app-integration/connections-api'
import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import {
  SyncRunDetailsDto,
  SyncRunListDto,
  SyncRunStatus,
  SyncTriggerSource,
  SyncType,
} from '@/src/services/api/wayd.schemas'
import { loadFailed } from '@/src/components/common'
import { apiErrorMessage } from '@/src/utils'
import { formatDuration } from '@/src/utils/duration'
import styles from './sync-history-tab.module.css'

// Work-sync per-workspace detail shape. The backend no longer exposes this as a typed DTO —
// `SyncRunDetailsDto.detailsJson` is an opaque string and each connector parses it against
// the schema it knows. This is the work-sync schema (matches `WorkspaceSyncDetail` written
// by `WorkSyncRunner`).
interface WorkspaceSyncDetail {
  internalWorkspaceId: string
  workspaceName?: string | null
  succeeded: boolean
  workItemsProcessed: number
  parentLinkChangesProcessed: number
  dependencyLinkChangesProcessed: number
  deletedWorkItemsProcessed: number
  // Absent from runs recorded before work item history was synced.
  workItemRevisionsProcessed?: number
  // Absent from runs recorded before history periods were counted.
  workItemHistoryPeriodsWritten?: number
  hadPartialFailure: boolean
  error?: string | null
}

export type SyncHistoryCategory = 'work' | 'people'

interface Props {
  connectionId: string
  category: SyncHistoryCategory
  /**
   * Whether the connection is currently active. Inactive connections can't be synced —
   * the Sync Now button is disabled and the backend rejects the request anyway. Passed
   * in by the page shell so this tab doesn't need its own connection query.
   */
  isActive: boolean
}

const STATUS_COLOR: Record<SyncRunStatus, string> = {
  [SyncRunStatus.Running]: 'processing',
  [SyncRunStatus.Succeeded]: 'success',
  [SyncRunStatus.Failed]: 'error',
  [SyncRunStatus.Cancelled]: 'warning',
}

const STATUS_LABEL: Record<SyncRunStatus, string> = {
  [SyncRunStatus.Running]: 'Running',
  [SyncRunStatus.Succeeded]: 'Succeeded',
  [SyncRunStatus.Failed]: 'Failed',
  [SyncRunStatus.Cancelled]: 'Cancelled',
}

const TRIGGER_LABEL: Record<SyncTriggerSource, string> = {
  [SyncTriggerSource.Scheduled]: 'Scheduled',
  [SyncTriggerSource.Manual]: 'Manual',
  [SyncTriggerSource.Api]: 'API',
}

const SYNC_TYPE_LABEL: Record<SyncType, string> = {
  [SyncType.Full]: 'Full',
  [SyncType.Differential]: 'Differential',
}

const RANGE_OPTIONS = [
  { label: 'Last 24 hours', value: 24 },
  { label: 'Last 7 days', value: 24 * 7 },
  { label: 'Last 30 days', value: 24 * 30 },
] as const

type RangeHours = (typeof RANGE_OPTIONS)[number]['value']

function toDate(value: string | Date): Date {
  return value instanceof Date ? value : new Date(value)
}

// --- Category-specific schemas + renderers -----------------------------------

interface PeopleSyncDetail {
  employeesFetched?: number
  employeesUpserted?: number
  employeesExcluded?: number
  exclusionBreakdown?: ExclusionBreakdownEntry[]
  errors?: string[]
}

interface ExclusionBreakdownEntry {
  orgTypeId: string
  orgReference: string
  displayName?: string | null
  count: number
}

// Work-sync runs recorded before the runner wrote camelCase stored PascalCase keys; lowering each
// key's first letter reads both.
function camelCaseKeys(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(camelCaseKeys)
  if (value && typeof value === 'object') {
    return Object.fromEntries(
      Object.entries(value).map(([key, inner]) => [
        key.charAt(0).toLowerCase() + key.slice(1),
        camelCaseKeys(inner),
      ]),
    )
  }
  return value
}

export function parseDetailsJson<T>(
  json: string | null | undefined,
): T | undefined {
  if (!json) return undefined
  try {
    return camelCaseKeys(JSON.parse(json)) as T
  } catch {
    return undefined
  }
}

function WorkExpandedRow({ syncRun }: { syncRun: SyncRunDetailsDto }) {
  const details = parseDetailsJson<WorkspaceSyncDetail[]>(syncRun.detailsJson)
  if (!details?.length) {
    return (
      <Typography.Text type="secondary" style={{ paddingLeft: 24 }}>
        No per-workspace details available.
      </Typography.Text>
    )
  }

  const workspaceColumns: TableColumnsType<WorkspaceSyncDetail> = [
    { title: 'Workspace', dataIndex: 'workspaceName', key: 'workspaceName' },
    {
      title: 'Status',
      key: 'status',
      render: (_, r) => (
        <Tag color={r.succeeded ? 'success' : 'error'}>
          {r.succeeded ? 'Succeeded' : 'Failed'}
        </Tag>
      ),
      width: 110,
    },
    { title: 'Items', dataIndex: 'workItemsProcessed', key: 'workItemsProcessed', width: 80 },
    { title: 'Parent links', dataIndex: 'parentLinkChangesProcessed', key: 'parentLinks', width: 110 },
    { title: 'Dep. links', dataIndex: 'dependencyLinkChangesProcessed', key: 'depLinks', width: 100 },
    { title: 'Deletions', dataIndex: 'deletedWorkItemsProcessed', key: 'deletions', width: 90 },
    { title: 'Revisions read', dataIndex: 'workItemRevisionsProcessed', key: 'revisions', width: 120 },
    { title: 'History periods', dataIndex: 'workItemHistoryPeriodsWritten', key: 'historyPeriods', width: 120 },
    {
      title: 'Error',
      dataIndex: 'error',
      key: 'error',
      render: (error: string | undefined) =>
        error ? (
          <Tooltip title={error}>
            <Typography.Text type="danger" style={{ cursor: 'pointer' }}>
              {error.length > 60 ? `${error.slice(0, 60)}…` : error}
            </Typography.Text>
          </Tooltip>
        ) : null,
    },
  ]

  return (
    <Table<WorkspaceSyncDetail>
      columns={workspaceColumns}
      dataSource={details}
      rowKey="internalWorkspaceId"
      pagination={false}
      size="small"
      style={{ margin: '0 24px 8px' }}
    />
  )
}

function PeopleExpandedRow({ syncRun }: { syncRun: SyncRunDetailsDto }) {
  const detail = parseDetailsJson<PeopleSyncDetail>(syncRun.detailsJson)

  if (!detail) {
    return (
      <Typography.Text type="secondary" style={{ paddingLeft: 24 }}>
        No details available.
      </Typography.Text>
    )
  }

  return (
    <Space orientation="vertical" style={{ paddingLeft: 24, paddingBottom: 8 }}>
      <Typography.Text>
        <strong>Employees fetched:</strong> {detail.employeesFetched ?? 0}
        {'  '}
        <strong>Employees upserted:</strong> {detail.employeesUpserted ?? 0}
        {(detail.employeesExcluded ?? 0) > 0 && (
          <>
            {'  '}
            <strong>Excluded:</strong> {detail.employeesExcluded}
          </>
        )}
      </Typography.Text>
      {(detail.exclusionBreakdown?.length ?? 0) > 0 && (
        <>
          <Typography.Text type="secondary">
            Excluded by rule:
          </Typography.Text>
          <ul style={{ margin: 0 }}>
            {detail.exclusionBreakdown!.map((b) => (
              <li key={`${b.orgTypeId}:${b.orgReference}`}>
                <Typography.Text>
                  <code>{b.orgTypeId}</code>
                  {b.displayName ? `: ${b.displayName}` : ` (${b.orgReference})`}
                  {' → '}
                  {b.count} worker{b.count === 1 ? '' : 's'}
                </Typography.Text>
              </li>
            ))}
          </ul>
        </>
      )}
      {detail.errors && detail.errors.length > 0 && (
        <>
          <Typography.Text type="danger">Errors:</Typography.Text>
          <ul style={{ margin: 0 }}>
            {detail.errors.map((e, i) => (
              <li key={i}>
                <Typography.Text type="danger">{e}</Typography.Text>
              </li>
            ))}
          </ul>
        </>
      )}
    </Space>
  )
}

function ExpandedRow({
  syncRunId,
  category,
}: {
  syncRunId: string
  category: SyncHistoryCategory
}) {
  const { data, isLoading, isFetching, error, refetch } =
    useGetSyncRunQuery(syncRunId)

  // The failure first: a Retry sets isLoading again while it runs.
  if (!data && loadFailed({ error })) {
    return (
      <Alert
        type="error"
        title="Failed to load sync run details."
        showIcon
        style={{ margin: '0 24px 8px' }}
        action={
          <Button size="small" loading={isFetching} onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }
  if (isLoading) return <Spin size="small" />
  if (!data) return null

  return category === 'people' ? (
    <PeopleExpandedRow syncRun={data} />
  ) : (
    <WorkExpandedRow syncRun={data} />
  )
}

const workCountColumns: TableColumnsType<SyncRunListDto> = [
  {
    title: 'Workspaces',
    key: 'workspaces',
    render: (_, r) => {
      const label = `${r.workspacesSucceeded}/${r.workspacesPlanned}`
      return r.workspacesFailed > 0 ? (
        <Typography.Text type="danger">{label}</Typography.Text>
      ) : (
        label
      )
    },
    width: 110,
  },
  {
    title: 'Items',
    dataIndex: 'workItemsProcessed',
    key: 'workItemsProcessed',
    width: 80,
  },
]

// People-sync metrics (employeesFetched, employeesUpserted) live in detailsJson, not on the
// SyncRunListDto. Exposing them as row-level columns would require fetching each run's details
// up front — N detail queries to populate one list. Leave the row narrow and let the expanded
// row carry the real numbers.
const peopleCountColumns: TableColumnsType<SyncRunListDto> = []

export default function SyncHistoryTab({ connectionId, category, isActive }: Props) {
  const messageApi = useMessage()
  const { hasClaim } = useAuth()
  const hasPermission = hasClaim('Permission', 'Permissions.Connections.Update')
  const canSync = hasPermission && isActive
  const disabledReason = !hasPermission
    ? 'Requires Connections: Update permission'
    : !isActive
      ? 'Activate the connection to enable sync'
      : undefined

  const [rangeHours, setRangeHours] = useState<RangeHours>(24)
  // The cutoff is computed when the user picks a range and stored as an ISO string
  // so the RTK Query cache key stays serializable (Redux flags raw Date objects).
  // Calling Date.now() in render would be impure; we only refresh it on change.
  const [sinceIso, setSinceIso] = useState<string>(
    () => new Date(Date.now() - 24 * 60 * 60 * 1000).toISOString(),
  )

  const handleRangeChange = (hours: RangeHours) => {
    setRangeHours(hours)
    setSinceIso(new Date(Date.now() - hours * 60 * 60 * 1000).toISOString())
  }

  // After clicking Sync now, the Hangfire job may take a moment to start. We keep
  // polling until either a Running row shows up (then the regular polling takes
  // over) or the grace period expires. waitingForRun is cleared by a setTimeout
  // scheduled inside the effect — never by a synchronous setState inside the
  // effect body, which the lint rule (rightly) flags as a cascading-render smell.
  const [waitingForRun, setWaitingForRun] = useState(false)

  useEffect(() => {
    if (!waitingForRun) return
    const handle = setTimeout(() => setWaitingForRun(false), 30000)
    return () => clearTimeout(handle)
  }, [waitingForRun])

  // Initial fetch — no polling here; pollingInterval is wired in the second
  // subscription below so it can react to data this call returns. RTK Query
  // coalesces both calls into a single underlying subscription since they share
  // the same cache key.
  const {
    data: runs,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetSyncRunsQuery({ connectionId, sinceIso })

  const isAnyRunning = runs?.some((r) => r.status === SyncRunStatus.Running) ?? false
  const shouldPoll = isAnyRunning || waitingForRun

  useGetSyncRunsQuery(
    { connectionId, sinceIso },
    { pollingInterval: shouldPoll ? 3000 : 0, skip: !shouldPoll },
  )

  const [runSync, { isLoading: isTriggeringSync }] = useRunSyncMutation()

  const handleSyncNow = async (syncType?: SyncType) => {
    try {
      await runSync({ connectionId, syncType }).unwrap()
      const label =
        syncType === SyncType.Full
          ? 'Full sync'
          : syncType === SyncType.Differential
            ? 'Differential sync'
            : 'Sync'
      messageApi.success(`${label} triggered — a new run will appear shortly.`)
      // The effect on [waitingForRun] schedules the 30 s reset.
      setWaitingForRun(true)
    } catch (error) {
      // A refusal (an inactive connection, say) gives its own reason.
      messageApi.error(apiErrorMessage(error, 'Failed to trigger sync.'))
    }
  }

  const sharedColumns: TableColumnsType<SyncRunListDto> = [
    {
      title: 'Started',
      dataIndex: 'startedAt',
      key: 'startedAt',
      render: (v: string | Date) => {
        const formatted = toDate(v).toLocaleString()
        return (
          <Tooltip title={formatted}>
            <span>{formatted}</span>
          </Tooltip>
        )
      },
      width: 180,
    },
    {
      title: 'Duration',
      key: 'duration',
      render: (_, r) =>
        r.finishedAt ? formatDuration(r.startedAt, r.finishedAt) : '—',
      width: 100,
    },
    {
      title: 'Status',
      dataIndex: 'status',
      key: 'status',
      render: (status: SyncRunStatus) => (
        <Tag
          color={STATUS_COLOR[status]}
          icon={status === SyncRunStatus.Running ? <SyncOutlined spin /> : undefined}
        >
          {STATUS_LABEL[status]}
        </Tag>
      ),
      width: 120,
    },
    {
      title: 'Trigger',
      dataIndex: 'triggerSource',
      key: 'triggerSource',
      render: (t: SyncTriggerSource) => TRIGGER_LABEL[t] ?? t,
      width: 100,
    },
  ]

  // Type column is meaningful for both categories now that PeopleSync exposes Full vs Differential.
  const typeColumn: TableColumnsType<SyncRunListDto> = [
    {
      title: 'Type',
      dataIndex: 'syncType',
      key: 'syncType',
      render: (t: SyncType) => SYNC_TYPE_LABEL[t] ?? t,
      width: 110,
    },
  ]

  const errorColumn: TableColumnsType<SyncRunListDto> = [
    {
      title: 'Error',
      dataIndex: 'errorMessage',
      key: 'errorMessage',
      render: (msg: string | undefined) =>
        msg ? (
          <Tooltip title={msg}>
            <Typography.Text type="danger" style={{ cursor: 'pointer' }}>
              {msg.length > 50 ? `${msg.slice(0, 50)}…` : msg}
            </Typography.Text>
          </Tooltip>
        ) : null,
    },
  ]

  const countColumns =
    category === 'people' ? peopleCountColumns : workCountColumns

  const columns: TableColumnsType<SyncRunListDto> = [
    ...sharedColumns,
    ...typeColumn,
    ...countColumns,
    ...errorColumn,
  ]

  const expandable: TableProps<SyncRunListDto>['expandable'] = {
    expandedRowRender: (record) => (
      <ExpandedRow syncRunId={record.id} category={category} />
    ),
    rowExpandable: () => true,
  }

  // Both categories now expose Diff vs Full. Differential silently degrades to Full inside the
  // runner when there's no prior successful run, so it's safe to show even on a fresh connection.
  const syncButtons = (
    <Space>
      <Button
        icon={<SyncOutlined />}
        disabled={!canSync}
        loading={isTriggeringSync}
        onClick={() => handleSyncNow(SyncType.Differential)}
      >
        Diff Sync
      </Button>
      <Button
        icon={<SyncOutlined />}
        disabled={!canSync}
        loading={isTriggeringSync}
        onClick={() => handleSyncNow(SyncType.Full)}
      >
        Full Sync
      </Button>
    </Space>
  )

  return (
    <Space
      orientation="vertical"
      style={{ width: '100%' }}
      size="middle"
      className={styles.expandRoot}
    >
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          gap: 8,
        }}
      >
        <Select<RangeHours>
          value={rangeHours}
          onChange={handleRangeChange}
          options={RANGE_OPTIONS.map((o) => ({ label: o.label, value: o.value }))}
          style={{ width: 160 }}
        />
        <Tooltip title={disabledReason}>{syncButtons}</Tooltip>
      </div>

      {/* The failure first, and only with nothing loaded: a failed poll keeps the runs. */}
      {!runs && loadFailed({ error }) ? (
        <Alert
          type="error"
          title="Failed to load sync run history."
          showIcon
          action={
            <Button size="small" loading={isFetching} onClick={() => refetch()}>
              Retry
            </Button>
          }
        />
      ) : isLoading ? (
        <Spin />
      ) : runs?.length === 0 ? (
        <Alert
          type="info"
          title="No sync runs in the selected window."
          showIcon
        />
      ) : (
        <Table<SyncRunListDto>
          columns={columns}
          dataSource={runs}
          rowKey="id"
          expandable={expandable}
          pagination={{ pageSize: 20, hideOnSinglePage: true }}
          size="small"
          loading={isLoading}
        />
      )}
    </Space>
  )
}
