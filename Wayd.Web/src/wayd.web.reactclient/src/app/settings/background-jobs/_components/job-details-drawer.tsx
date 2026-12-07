'use client'

import { useGetJobDetailQuery } from '@/src/store/features/admin/background-jobs-api'
import useAuth from '@/src/components/contexts/auth'
import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { getDrawerWidthPixels, toApiResponseError } from '@/src/utils'
import { Button, Drawer, Flex, Result, Space, Table, Typography } from 'antd'
import { FC, useState } from 'react'
import { LabeledContent } from '@/src/components/common/content'
import useBackgroundJobActions from './use-background-job-actions'
import { isRequeueableState } from './job-health'
import { type Instant } from '@/src/utils/instant'

export interface JobDetailsDrawerProps {
  jobId: string
  drawerOpen: boolean
  onDrawerClose: () => void
}

const preStyle: React.CSSProperties = {
  margin: 0,
  padding: '8px 12px',
  borderRadius: 'var(--ant-border-radius)',
  backgroundColor: 'var(--ant-color-fill-quaternary)',
  overflowX: 'auto',
  fontSize: 'var(--ant-font-size-sm)',
}

const formatTimestamp = (value?: Instant | null): string | undefined =>
  value ? new Date(value).toLocaleString() : undefined

const JobDetailsDrawer: FC<JobDetailsDrawerProps> = ({
  jobId,
  drawerOpen,
  onDrawerClose,
}) => {
  const [size, setSize] = useState(() => getDrawerWidthPixels())
  const { hasPermissionClaim } = useAuth()

  const canRun = hasPermissionClaim('Permissions.BackgroundJobs.Run')
  const canDelete = hasPermissionClaim('Permissions.BackgroundJobs.Delete')

  const jobQuery = useGetJobDetailQuery(jobId)
  const { data: job, isLoading } = jobQuery
  const { handleRequeue, handleDelete } = useBackgroundJobActions()
  const failed = !job && loadFailed(jobQuery)

  const canRequeue = canRun && isRequeueableState(job?.state)

  const extraActions =
    job && (canRequeue || canDelete) ? (
      <Space>
        {canRequeue && (
          <Button onClick={() => handleRequeue(job, onDrawerClose)}>
            Requeue
          </Button>
        )}
        {canDelete && (
          <Button danger onClick={() => handleDelete(job, onDrawerClose)}>
            Delete
          </Button>
        )}
      </Space>
    ) : undefined

  return (
    <Drawer
      title={job ? `${job.type}.${job.action}` : 'Job'}
      placement="right"
      onClose={onDrawerClose}
      open={drawerOpen}
      loading={isLoading && !failed}
      size={size}
      resizable={{
        onResize: (newSize) => setSize(newSize),
      }}
      destroyOnHidden={true}
      extra={extraActions}
    >
      {failed ? (
        toApiResponseError(jobQuery.error)?.status === 404 ? (
          <Result
            status="404"
            title="Job not found"
            subTitle="It may have expired or been deleted."
          />
        ) : (
          <LoadFailedAlert query={jobQuery} title="Failed to load the job." />
        )
      ) : (
        <Flex vertical gap={10}>
          <LabeledContent label="Job Id">{job?.id}</LabeledContent>
          <LabeledContent label="State">{job?.state}</LabeledContent>
          <LabeledContent label="Type">
            {job ? `${job.namespace}.${job.type}` : undefined}
          </LabeledContent>
          <LabeledContent label="Method">{job?.action}</LabeledContent>
          <LabeledContent label="Created">
            {formatTimestamp(job?.createdAt)}
          </LabeledContent>
          {job?.expiresAt && (
            <LabeledContent label="Expires">
              {formatTimestamp(job.expiresAt)}
            </LabeledContent>
          )}
          {job?.arguments && job.arguments.length > 0 && (
            <LabeledContent label="Arguments">
              <pre style={preStyle}>{job.arguments.join('\n')}</pre>
            </LabeledContent>
          )}
          {job?.exceptionType && (
            <LabeledContent label="Exception Type">
              {job.exceptionType}
            </LabeledContent>
          )}
          {job?.exceptionMessage && (
            <LabeledContent label="Exception Message">
              {job.exceptionMessage}
            </LabeledContent>
          )}
          {job?.exceptionDetails && (
            <LabeledContent label="Stack Trace">
              <pre style={preStyle}>{job.exceptionDetails}</pre>
            </LabeledContent>
          )}
          {job?.history && job.history.length > 0 && (
            <LabeledContent label="State History">
              <Table
                size="small"
                pagination={false}
                rowKey="key"
                // A job can pass through the same state many times, so the
                // position in its fixed, newest-first history is the identity.
                dataSource={job.history.map((entry, position) => ({
                  ...entry,
                  key: `${position}-${entry.state}`,
                }))}
                columns={[
                  { title: 'State', dataIndex: 'state', key: 'state' },
                  {
                    title: 'Changed',
                    dataIndex: 'changedAt',
                    key: 'changedAt',
                    render: (value: Instant | undefined) =>
                      formatTimestamp(value),
                  },
                  {
                    title: 'Reason',
                    dataIndex: 'reason',
                    key: 'reason',
                    render: (value: string | undefined) =>
                      value ? (
                        <Typography.Text type="secondary">
                          {value}
                        </Typography.Text>
                      ) : null,
                  },
                ]}
              />
            </LabeledContent>
          )}
        </Flex>
      )}
    </Drawer>
  )
}

export default JobDetailsDrawer
