import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import JobDetailsDrawer from './job-details-drawer'

const mockRefetch = vi.fn()
let mockJob: {
  data?: object
  error?: unknown
  isLoading: boolean
  isFetching: boolean
}

// Every permission held.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The job load the test sets.
vi.mock(
  import('@/src/store/features/admin/background-jobs-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetJobDetailQuery: () => ({ ...mockJob, refetch: mockRefetch }),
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

// The requeue and delete actions are tested with their hook.
vi.mock(import('./use-background-job-actions'), async (importOriginal) => ({
  ...(await importOriginal()),
  default: () => ({
    handleRequeue: vi.fn(),
    handleDelete: vi.fn(),
    handleRemoveRecurring: vi.fn(),
    handleBulkRequeue: vi.fn(),
    handleBulkDelete: vi.fn(),
  }),
}))

const renderDrawer = () =>
  render(<JobDetailsDrawer jobId="42" drawerOpen onDrawerClose={vi.fn()} />)

const FAILED = 'Failed to load the job.'

describe('JobDetailsDrawer', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockJob = {
      data: {
        id: '42',
        type: 'PeopleSync',
        action: 'Run',
        namespace: 'Wayd',
        state: 'Failed',
      },
      isLoading: false,
      isFetching: false,
    }
  })

  it('shows the job', () => {
    // Arrange / Act
    renderDrawer()

    // Assert
    expect(screen.getByText('PeopleSync.Run')).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })

  it('says a job that no longer exists was not found', () => {
    // Arrange
    mockJob = {
      error: refused({ status: 404 }),
      isLoading: false,
      isFetching: false,
    }

    // Act
    renderDrawer()

    // Assert
    expect(screen.getByText('Job not found')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('offers Retry when the job fails to load', async () => {
    // Arrange
    mockJob = {
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }
    renderDrawer()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText(FAILED)).toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })

  it('keeps Retry up, spinning, while it runs', () => {
    // Arrange — how RTK reports a refetch after a failure
    mockJob = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    renderDrawer()

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })
})
