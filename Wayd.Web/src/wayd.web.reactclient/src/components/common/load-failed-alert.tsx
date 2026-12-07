'use client'

import { Alert, Button } from 'antd'
import { FC } from 'react'

/** The parts of an RTK Query result a failed load and its Retry read. */
export interface RetryableQuery {
  error?: unknown
  isFetching: boolean
  refetch: () => unknown
}

/**
 * Whether a query's last load failed, and still counts as failed while a
 * Retry runs. RTK Query clears `isError` as soon as a refetch starts (and,
 * with no data, sets `isLoading` again) but keeps `error` until the refetch
 * settles, so a view gated on `isError`, or that shows its loading state
 * first, drops the Retry the moment it is clicked.
 */
export const loadFailed = (query: Pick<RetryableQuery, 'error'>): boolean =>
  query.error !== undefined

export interface LoadFailedAlertProps {
  /** The query that failed; its Retry spins while the refetch runs. */
  query: RetryableQuery
  /** What failed to load, as a sentence: "Failed to load the settings." */
  title: string
}

/**
 * A failed load in place of what it would have shown, with a Retry. Render it
 * while {@link loadFailed} holds, ahead of any loading state, so it stays up
 * through the Retry and shows it under way.
 */
const LoadFailedAlert: FC<LoadFailedAlertProps> = ({ query, title }) => (
  <Alert
    type="error"
    showIcon
    title={title}
    action={
      <Button
        size="small"
        loading={query.isFetching}
        onClick={() => query.refetch()}
      >
        Retry
      </Button>
    }
  />
)

export default LoadFailedAlert
