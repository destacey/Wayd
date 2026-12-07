import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  StatusRemapPreviewDto,
  WorkflowAssignmentDto,
} from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import ReassignWorkflowModal from './reassign-workflow-modal'

const mockReassign = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const refetchWorkflows = vi.fn()
const refetchPreview = vi.fn()
const refetchTarget = vi.fn()
let workflowsError: unknown
let workflowsFetching = false
let previewError: unknown
let targetError: unknown

const status = (id: string, name: string) => ({
  id,
  name,
  category: { id: 1, name: 'Active' },
  alias: 0,
  order: 1,
  isRetired: false,
})

const preview = {
  from: { id: 'standard', key: 1, name: 'Standard' },
  to: { id: 'lean', key: 2, name: 'Lean' },
  entries: [
    {
      from: status('doing', 'Doing'),
      to: status('active', 'Active'),
      matchedBy: 'Category',
      recordCount: 4,
    },
  ],
  isComplete: true,
  affectedRecordCount: 4,
} satisfies Partial<StatusRemapPreviewDto> as StatusRemapPreviewDto

// Only the toasts the modal shows.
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

// The workflows to move to, the preview, the target's statuses and the
// reassign, so each one's result can be chosen.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetStatusWorkflowsQuery: () => ({
        data: workflowsError
          ? undefined
          : [
              { id: 'standard', key: 1, name: 'Standard', statusCount: 3 },
              { id: 'lean', key: 2, name: 'Lean', statusCount: 2 },
            ],
        error: workflowsError,
        isFetching: workflowsFetching,
        refetch: refetchWorkflows,
      }),
      usePreviewStatusRemapQuery: (_: unknown, options: { skip: boolean }) => ({
        data: options.skip || previewError ? undefined : preview,
        error: options.skip ? undefined : previewError,
        isFetching: false,
        refetch: refetchPreview,
      }),
      useGetStatusWorkflowQuery: (_: unknown, options: { skip: boolean }) => ({
        data:
          options.skip || targetError
            ? undefined
            : { statuses: [status('active', 'Active')] },
        error: options.skip ? undefined : targetError,
        isFetching: false,
        refetch: refetchTarget,
      }),
      useReassignWorkflowMutation: () => [mockReassign, { isLoading: false }],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/status-workflows-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/status-workflows-api')
    >),
  }),
)

const assignment = {
  id: 'a-1',
  owner: { key: 'Release', name: 'Release' },
  workflow: { id: 'standard', key: 1, name: 'Standard' },
} satisfies Partial<WorkflowAssignmentDto> as WorkflowAssignmentDto

const onFormComplete = vi.fn()

const renderModal = () =>
  render(
    <ReassignWorkflowModal
      assignment={assignment}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )

const chooseLean = async (user: ReturnType<typeof userEvent.setup>) => {
  await user.click(screen.getByRole('combobox'))
  await user.click(await screen.findByTitle('Lean (2 statuses)'))
  await user.click(screen.getByRole('button', { name: 'Next' }))
}

/** Chooses Lean and steps through to the Reassign button. */
const reviewAndReassign = async (user: ReturnType<typeof userEvent.setup>) => {
  await chooseLean(user)
  await user.click(screen.getByRole('button', { name: 'Next' }))
  await user.click(screen.getByRole('button', { name: 'Reassign' }))
}

describe('ReassignWorkflowModal', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    workflowsError = undefined
    workflowsFetching = false
    previewError = undefined
    targetError = undefined
    mockReassign.mockReturnValue({ unwrap: () => Promise.resolve(4) })
  })

  it('reassigns with the mapping and closes', async () => {
    // Arrange
    const user = userEvent.setup()
    renderModal()

    // Act
    await reviewAndReassign(user)

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockReassign).toHaveBeenCalledWith({
      assignmentId: 'a-1',
      request: {
        targetWorkflowId: 'lean',
        decisions: [{ fromStatusId: 'doing', toStatusId: 'active' }],
      },
    })
    expect(mockSuccess).toHaveBeenCalledWith('4 record(s) moved to Lean.')
  })

  it.each([
    ...failedSubmits(
      'An error occurred while reassigning the workflow. Please try again.',
    ),
    [
      'a 422 shows its messages',
      refused({
        status: 422,
        errors: { Decisions: ['Every status needs a target.'] },
      }),
      'Every status needs a target.',
    ] as const,
  ])('%s once and goes back to the mapping', async (_, error, toast) => {
    // Arrange
    const user = userEvent.setup()
    mockReassign.mockReturnValue({ unwrap: () => Promise.reject(error) })
    renderModal()

    // Act
    await reviewAndReassign(user)

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
    expect(screen.getByText('Doing')).toBeInTheDocument()
  })

  it('keeps the workflows failure up, its Retry spinning, while a retry runs', () => {
    // Arrange
    workflowsError = refused({ status: 500 })
    workflowsFetching = true

    // Act
    renderModal()

    // Assert
    expect(
      screen.getByText('Failed to load the workflows to move to.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('offers Retry instead of an empty list when the workflows fail to load', async () => {
    // Arrange
    const user = userEvent.setup()
    workflowsError = refused({ status: 500 })
    renderModal()

    // Act
    await user.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the workflows to move to.'),
    ).toBeInTheDocument()
    expect(refetchWorkflows).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
  })

  it.each([
    [
      'the preview',
      () => (previewError = refused({ status: 500 })),
      refetchPreview,
    ],
    [
      'the target',
      () => (targetError = refused({ status: 500 })),
      refetchTarget,
    ],
  ])(
    'offers Retry for the mapping when %s fails to load',
    async (_, fail, refetch) => {
      // Arrange
      const user = userEvent.setup()
      fail()
      renderModal()
      await chooseLean(user)

      // Act
      await user.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(
        screen.getByText('Failed to load the status mapping.'),
      ).toBeInTheDocument()
      expect(refetch).toHaveBeenCalledTimes(1)
      expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
    },
  )
})
