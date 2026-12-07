import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import SyncHistoryTab, { parseDetailsJson } from './sync-history-tab'

const mockRunSync = vi.fn()
const mockRefetch = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()

interface RunsState {
  data?: unknown[]
  isLoading: boolean
  isFetching: boolean
  error?: unknown
}
let mockRuns: RunsState
let mockRun: RunsState = { isLoading: true, isFetching: true }
const mockRunRefetch = vi.fn()

// Connections.Update granted, so the sync buttons are enabled.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the tab shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: mockSuccess }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

// The run history and the sync trigger, so their results can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetSyncRunsQuery: () => ({ ...mockRuns, refetch: mockRefetch }),
      useGetSyncRunQuery: () => ({ ...mockRun, refetch: mockRunRefetch }),
      useRunSyncMutation: () => [mockRunSync, { isLoading: false }],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/app-integration/connections-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/app-integration/connections-api')
    >),
  }),
)

describe('parseDetailsJson', () => {
  it('reads camelCase details as written', () => {
    // Arrange
    const json = '[{"workItemsProcessed":7}]'

    // Act
    const details = parseDetailsJson<{ workItemsProcessed: number }[]>(json)

    // Assert
    expect(details).toEqual([{ workItemsProcessed: 7 }])
  })

  it('reads PascalCase details recorded by older work syncs', () => {
    // Arrange
    const json = '[{"InternalWorkspaceId":"ws-1","WorkItemsProcessed":7}]'

    // Act
    const details =
      parseDetailsJson<
        { internalWorkspaceId: string; workItemsProcessed: number }[]
      >(json)

    // Assert
    expect(details).toEqual([
      { internalWorkspaceId: 'ws-1', workItemsProcessed: 7 },
    ])
  })

  it('lowers keys in nested objects', () => {
    // Arrange
    const json = '{"Breakdown":[{"OrgTypeId":"t-1"}]}'

    // Act
    const details = parseDetailsJson<{ breakdown: { orgTypeId: string }[] }>(
      json,
    )

    // Assert
    expect(details).toEqual({ breakdown: [{ orgTypeId: 't-1' }] })
  })

  it('returns undefined for empty or malformed json', () => {
    // Arrange
    const inputs = [null, '{not json']

    // Act
    const results = inputs.map((json) => parseDetailsJson(json))

    // Assert
    expect(results).toEqual([undefined, undefined])
  })
})

describe('SyncHistoryTab', () => {
  const renderTab = async () =>
    await act(async () =>
      render(<SyncHistoryTab connectionId="c-3" category="work" isActive />),
    )

  beforeEach(() => {
    vi.clearAllMocks()
    mockRuns = { data: [], isLoading: false, isFetching: false }
    mockRunSync.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('queues a full sync', async () => {
    // Arrange
    await renderTab()

    // Act
    await userEvent.click(screen.getByRole('button', { name: /Full Sync/ }))

    // Assert
    expect(mockRunSync).toHaveBeenCalledWith({
      connectionId: 'c-3',
      syncType: 'Full',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Full sync triggered — a new run will appear shortly.',
    )
  })

  it.each([
    [
      'a refusal shows its reason',
      refused({ status: 400, detail: 'Connection is inactive.' }),
      'Connection is inactive.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'Hangfire storage unavailable' }),
      'Failed to trigger sync.',
    ],
  ])('%s once and leaves the buttons usable', async (_, error, toast) => {
    // Arrange
    mockRunSync.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderTab()

    // Act
    await userEvent.click(screen.getByRole('button', { name: /Diff Sync/ }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(screen.getByRole('button', { name: /Diff Sync/ })).toBeEnabled()
  })

  it('offers Retry when the history fails to load, rather than reading as empty', async () => {
    // Arrange
    mockRuns = {
      data: undefined,
      isLoading: false,
      isFetching: false,
      error: refused({ status: 500 }),
    }
    await renderTab()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(
      screen.queryByText('No sync runs in the selected window.'),
    ).not.toBeInTheDocument()
  })

  it('keeps Retry up, spinning, while it runs', async () => {
    // Arrange
    mockRuns = {
      data: undefined,
      isLoading: true,
      isFetching: true,
      error: refused({ status: 500 }),
    }

    // Act
    await renderTab()

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it("keeps a run's failed details up, their Retry spinning, while a retry runs", async () => {
    // Arrange
    mockRuns = {
      data: [
        {
          id: 'run-1',
          startedAt: '2026-01-05T10:00:00Z',
          status: 'Failed',
          triggerSource: 'Manual',
          syncType: 'Full',
          workItemsProcessed: 0,
        },
      ],
      isLoading: false,
      isFetching: false,
    }
    mockRun = {
      isLoading: true,
      isFetching: true,
      error: refused({ status: 500 }),
    }
    await renderTab()

    // Act
    await userEvent.click(screen.getByRole('button', { name: /expand row/i }))

    // Assert
    expect(
      screen.getByText('Failed to load sync run details.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('keeps the runs when a poll fails', async () => {
    // Arrange
    mockRuns = {
      data: [],
      isLoading: false,
      isFetching: false,
      error: refused({ status: 500 }),
    }

    // Act
    await renderTab()

    // Assert
    expect(
      screen.getByText('No sync runs in the selected window.'),
    ).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })
})
