import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { BackgroundJobTypeDto } from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import CreateRecurringJobForm, {
  toSchedulableOptions,
} from './create-recurring-job-form'

const mockCreate = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission check the hook makes.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the form shows.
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

// The real useModalForm, reporting the form valid because jsdom never refires useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// Only the create call.
vi.mock(
  import('@/src/store/features/admin/background-jobs-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useCreateRecurringJobMutation: () => [mockCreate],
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

const resolves = (value: unknown = null) => ({
  unwrap: () => Promise.resolve(value),
})
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const jobType = (
  id: number,
  name: string,
  isSchedulable: boolean,
): BackgroundJobTypeDto =>
  ({
    id,
    name,
    description: '',
    order: id,
    groupName: 'Test Jobs',
    isSchedulable,
  }) as BackgroundJobTypeDto

describe('create-recurring-job-form helpers', () => {
  describe('toSchedulableOptions', () => {
    it('should omit job types that cannot be scheduled', () => {
      // Arrange
      const jobTypes = [
        jobType(0, 'People Full Sync', true),
        jobType(1003, 'Iterations Sync', false),
      ]

      // Act
      const options = toSchedulableOptions(jobTypes)

      // Assert
      expect(options).toEqual([{ value: 0, label: 'People Full Sync' }])
    })

    it('should offer every schedulable job type', () => {
      // Arrange
      const jobTypes = [
        jobType(0, 'People Full Sync', true),
        jobType(1, 'Work Full Sync', true),
        jobType(2000, 'Portfolio Rank Rebalance', true),
      ]

      // Act
      const options = toSchedulableOptions(jobTypes)

      // Assert
      expect(options).toHaveLength(3)
      expect(options.map((o) => o.value)).toEqual([0, 1, 2000])
    })

    it('should return no options when nothing is schedulable', () => {
      // Offering a non-schedulable type produced a 500 from the recurring
      // endpoint, which is the bug this filter exists to prevent.
      // Arrange
      const jobTypes = [
        jobType(1001, 'Strategic Themes Sync', false),
        jobType(1002, 'Projects Sync', false),
      ]

      // Act
      const options = toSchedulableOptions(jobTypes)

      // Assert
      expect(options).toEqual([])
    })

    it('should map each option to the id and display name', () => {
      // Arrange / Act
      const options = toSchedulableOptions([jobType(3, 'People Diff Sync', true)])

      // Assert
      expect(options[0]).toEqual({ value: 3, label: 'People Diff Sync' })
    })
  })
})

describe('CreateRecurringJobForm', () => {
  const onFormCreate = vi.fn()
  const onFormCancel = vi.fn()

  const fillAndCreate = async () => {
    await act(async () =>
      render(
        <CreateRecurringJobForm
          jobTypes={[jobType(0, 'People Full Sync', true)]}
          onFormCreate={onFormCreate}
          onFormCancel={onFormCancel}
        />,
      ),
    )
    await userEvent.type(screen.getByLabelText('Job Id'), 'nightly-people')
    await userEvent.click(screen.getByLabelText('Job Type'))
    const options = await screen.findAllByTitle('People Full Sync')
    await userEvent.click(options[options.length - 1])
    await userEvent.type(screen.getByLabelText('Cron Expression'), '0 2 * * *')
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))
  }

  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockCreate.mockReturnValue(resolves())
  })

  it('creates the schedule and closes', async () => {
    // Arrange / Act
    await fillAndCreate()

    // Assert
    await waitFor(() => expect(onFormCreate).toHaveBeenCalledTimes(1))
    expect(mockCreate).toHaveBeenCalledWith({
      jobId: 'nightly-people',
      jobTypeId: 0,
      cronExpression: '0 2 * * *',
    })
  })

  it('opens only for someone who may run jobs', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await act(async () =>
      render(
        <CreateRecurringJobForm
          jobTypes={[]}
          onFormCreate={onFormCreate}
          onFormCancel={onFormCancel}
        />,
      ),
    )

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.BackgroundJobs.Run',
    )
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    mockCreate.mockReturnValue(
      rejects(
        refused({
          status: 422,
          errors: { CronExpression: ['The cron expression is not valid.'] },
        }),
      ),
    )

    // Act
    await fillAndCreate()

    // Assert
    expect(
      await screen.findByText('The cron expression is not valid.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormCreate).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while creating a recurring job.'),
  )('%s once and stays open', async (_, error, toast) => {
    // Arrange
    mockCreate.mockReturnValue(rejects(error))

    // Act
    await fillAndCreate()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormCreate).not.toHaveBeenCalled()
  })
})
