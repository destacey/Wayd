import React from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import BackgroundJobsListPage from './page'

const mockRunJob = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockRefetchStatistics = vi.fn()
let mockStatistics: {
  data?: object
  error?: unknown
  isLoading: boolean
  isFetching: boolean
}

// Every permission held, so Run a Job shows.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the page shows.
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

// The page itself, not its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: React.ComponentType<any>) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
}))

// The document title is not under test.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

// The statistics the test sets, one job type to run, and the run call.
vi.mock(
  import('@/src/store/features/admin/background-jobs-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetJobStatisticsQuery: () => ({
        ...mockStatistics,
        refetch: mockRefetchStatistics,
      }),
      useGetJobServersQuery: () => ({ data: [] }),
      useGetJobTypesQuery: () => ({
        data: [
          {
            id: 5,
            name: 'People Sync',
            groupName: 'Organization',
            order: 1,
            isSchedulable: true,
          },
        ],
      }),
      useRunJobMutation: () => [mockRunJob],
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

// The tabs load their own grids, tested on their own.
vi.mock(import('./_components/jobs-tab'), () => ({ default: () => <></> }))
vi.mock(import('./_components/recurring-jobs-tab'), () => ({
  default: () => <></>,
}))
vi.mock(import('./_components/job-servers-tab'), () => ({
  default: () => <></>,
}))

// The summary stands in for itself, so a test sees whether it was offered.
vi.mock(import('./_components/job-health-summary'), () => ({
  default: () => <section aria-label="job health" />,
}))

const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const runPeopleSync = async () => {
  await userEvent.click(screen.getByRole('button', { name: /Run a Job/ }))
  await userEvent.click(await screen.findByText('People Sync'))
}

const FAILED = 'Failed to load the job statistics.'

describe('BackgroundJobsListPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockStatistics = { data: {}, isLoading: false, isFetching: false }
    mockRunJob.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('queues a job', async () => {
    // Arrange
    await act(async () => render(<BackgroundJobsListPage />))

    // Act
    await runPeopleSync()

    // Assert
    expect(mockRunJob).toHaveBeenCalledWith(5)
    expect(mockSuccess).toHaveBeenCalledWith('People Sync queued.')
  })

  it.each(failedSubmits('Failed to queue People Sync.'))(
    'says why a job could not be queued: %s once',
    async (_, error, toast) => {
      // Arrange
      mockRunJob.mockReturnValue(rejects(error))
      await act(async () => render(<BackgroundJobsListPage />))

      // Act
      await runPeopleSync()

      // Assert
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockSuccess).not.toHaveBeenCalled()
    },
  )

  it('offers Retry in place of the summary when the statistics fail to load', async () => {
    // Arrange
    mockStatistics = {
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }
    await act(async () => render(<BackgroundJobsListPage />))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText(FAILED)).toBeInTheDocument()
    expect(
      screen.queryByRole('region', { name: 'job health' }),
    ).not.toBeInTheDocument()
    expect(mockRefetchStatistics).toHaveBeenCalledTimes(1)
  })

  it('keeps the last statistics when a poll fails', async () => {
    // Arrange
    mockStatistics = {
      data: {},
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }

    // Act
    await act(async () => render(<BackgroundJobsListPage />))

    // Assert
    expect(
      screen.getByRole('region', { name: 'job health' }),
    ).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })
})
