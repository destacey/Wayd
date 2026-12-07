// @vitest-environment jsdom
import { act, renderHook } from '@testing-library/react'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import useBackgroundJobActions, {
  describeBulkOutcome,
} from './use-background-job-actions'

const mockRequeue = vi.fn()
const mockDelete = vi.fn()
const mockRemoveRecurring = vi.fn()
const mockRequeueJobs = vi.fn()
const mockDeleteJobs = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()

interface ConfirmConfig {
  onOk?: () => unknown
  onCancel?: () => unknown
}

/** The last dialog an action opened, so confirming it can be exercised. */
let lastConfirm: ConfirmConfig | undefined

// Only useApp is read, for its confirm dialog. Capturing the config tests what
// confirming does without rendering antd's portal.
vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    App: {
      ...actual.App,
      useApp: () => ({
        modal: {
          confirm: (config: ConfirmConfig) => {
            lastConfirm = config
          },
        },
      }),
    } as unknown as typeof actual.App,
  }
})

// The calls the actions make, each answering through unwrap as RTK's do.
vi.mock(
  import('@/src/store/features/admin/background-jobs-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useRequeueJobMutation: () => [
        (id: string) => ({ unwrap: () => mockRequeue(id) }),
      ],
      useDeleteJobMutation: () => [
        (id: string) => ({ unwrap: () => mockDelete(id) }),
      ],
      useRemoveRecurringJobMutation: () => [
        (id: string) => ({ unwrap: () => mockRemoveRecurring(id) }),
      ],
      useRequeueJobsMutation: () => [
        (ids: string[]) => ({ unwrap: () => mockRequeueJobs(ids) }),
      ],
      useDeleteJobsMutation: () => [
        (ids: string[]) => ({ unwrap: () => mockDeleteJobs(ids) }),
      ],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/background-jobs-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/background-jobs-api')
    >),
  }),
)

// Only the toasts the actions show.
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

const job = { id: '42', action: 'SyncPeople' }

describe('describeBulkOutcome', () => {
  it('should report success when every job was acted on', () => {
    // Arrange / Act
    const result = describeBulkOutcome('Requeued', { total: 5, failed: 0 })

    // Assert
    expect(result).toEqual({ ok: true, text: 'Requeued 5 jobs.' })
  })

  it('should use the singular for one job', () => {
    // Arrange / Act
    const result = describeBulkOutcome('Deleted', { total: 1, failed: 0 })

    // Assert
    expect(result).toEqual({ ok: true, text: 'Deleted 1 job.' })
  })

  it('should report how many of the batch failed', () => {
    // Arrange / Act
    const result = describeBulkOutcome('Requeued', { total: 5, failed: 2 })

    // Assert
    expect(result.ok).toBe(false)
    expect(result.text).toBe(
      'Requeued 3 of 5 jobs; 2 failed. They may have changed state — refresh and try again.',
    )
  })
})

describe('useBackgroundJobActions', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    lastConfirm = undefined
  })

  type Actions = ReturnType<typeof useBackgroundJobActions>

  describe.each([
    {
      action: 'requeue',
      mock: mockRequeue,
      run: async (actions: Actions) => actions.handleRequeue(job),
      fallback: 'Failed to requeue the job.',
    },
    {
      action: 'delete',
      mock: mockDelete,
      run: async (actions: Actions) => {
        actions.handleDelete(job)
        await lastConfirm?.onOk?.()
      },
      fallback: 'Failed to delete the job.',
    },
    {
      action: 'remove a schedule',
      mock: mockRemoveRecurring,
      run: async (actions: Actions) => {
        actions.handleRemoveRecurring('nightly-people')
        await lastConfirm?.onOk?.()
      },
      fallback: 'Failed to remove the recurring job.',
    },
  ])('when $action is refused', ({ mock, run, fallback }) => {
    it.each(failedSubmits(fallback))('%s once', async (_, error, toast) => {
      // Arrange
      mock.mockRejectedValue(error)
      const { result } = renderHook(() => useBackgroundJobActions())

      // Act
      await act(() => run(result.current))

      // Assert
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockSuccess).not.toHaveBeenCalled()
    })
  })

  it.each(failedSubmits('Failed to requeue the jobs.'))(
    'keeps the selection when a bulk requeue fails: %s once',
    async (_, error, toast) => {
      // Arrange
      mockRequeueJobs.mockRejectedValue(error)
      const { result } = renderHook(() => useBackgroundJobActions())

      // Act
      let completed: boolean | undefined
      await act(async () => {
        completed = await result.current.handleBulkRequeue([job])
      })

      // Assert
      expect(completed).toBe(false)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )

  it.each(failedSubmits('Failed to delete the jobs.'))(
    'keeps the selection when a bulk delete fails: %s once',
    async (_, error, toast) => {
      // Arrange
      mockDeleteJobs.mockRejectedValue(error)
      const { result } = renderHook(() => useBackgroundJobActions())
      let deleting: Promise<boolean> = Promise.resolve(true)
      act(() => {
        deleting = result.current.handleBulkDelete([job])
      })

      // Act
      await act(async () => {
        await lastConfirm?.onOk?.()
      })

      // Assert
      await expect(deleting).resolves.toBe(false)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )

  it('clears the selection once a bulk requeue lands', async () => {
    // Arrange
    mockRequeueJobs.mockResolvedValue({ total: 1, failed: 0 })
    const { result } = renderHook(() => useBackgroundJobActions())

    // Act
    let completed: boolean | undefined
    await act(async () => {
      completed = await result.current.handleBulkRequeue([job])
    })

    // Assert
    expect(completed).toBe(true)
    expect(mockSuccess).toHaveBeenCalledWith('Requeued 1 job.')
  })
})
