import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  WorkflowSchemeChangePreviewDto,
  WorkflowSchemeDetailsDto,
  WorkflowOwnership,
} from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import ChangeSchemeWorkflowModal, {
  type SchemeWorkflowChange,
} from './change-scheme-workflow-modal'

const changeDefault = vi.fn()
const setEntry = vi.fn()
const mockError = vi.fn()
const refetchPreview = vi.fn()
const refetchWorkflows = vi.fn()
const refetchRecordTypes = vi.fn()
let preview: WorkflowSchemeChangePreviewDto | undefined
let previewError: unknown
let workflowsError: unknown
let recordTypesError: unknown
let entryPreviewArgs: unknown

const recordType = (id: string, name: string) => ({
  id,
  key: 1,
  name,
  owner: { key: 'work.item', name: 'Work Item' },
  ownership: WorkflowOwnership.Owned,
  isActive: true,
})

// Only the toasts the modal shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ success: vi.fn(), error: mockError }),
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

// The published workflows to choose from, and the chosen one's statuses.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetStatusWorkflowsQuery: () => ({
        data: workflowsError
          ? undefined
          : [
              { id: 'standard', key: 1, name: 'Standard' },
              { id: 'lean', key: 2, name: 'Lean' },
            ],
        error: workflowsError,
        isFetching: false,
        refetch: refetchWorkflows,
      }),
      useGetStatusWorkflowQuery: () => ({
        data: { statuses: [] },
        isFetching: false,
        refetch: vi.fn(),
      }),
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

// The previews, the record types, and the two saves, so each can be chosen.
vi.mock(
  import('@/src/store/features/common/workflow-schemes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetRecordTypesQuery: () => ({
        data: recordTypesError
          ? undefined
          : [recordType('bug', 'Bug'), recordType('story', 'Story')],
        error: recordTypesError,
        isFetching: false,
        refetch: refetchRecordTypes,
      }),
      usePreviewWorkflowSchemeDefaultQuery: (
        _: unknown,
        options: { skip: boolean },
      ) => ({
        data: options.skip ? undefined : preview,
        error: options.skip ? undefined : previewError,
        isFetching: false,
        refetch: refetchPreview,
      }),
      usePreviewWorkflowSchemeEntryQuery: (
        args: unknown,
        options: { skip: boolean },
      ) => {
        if (!options.skip) entryPreviewArgs = args
        return {
          data: options.skip ? undefined : preview,
          error: options.skip ? undefined : previewError,
          isFetching: false,
          refetch: refetchPreview,
        }
      },
      useChangeWorkflowSchemeDefaultMutation: () => [
        changeDefault,
        { isLoading: false },
      ],
      useSetWorkflowSchemeEntryMutation: () => [setEntry, { isLoading: false }],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/workflow-schemes-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/workflow-schemes-api')
    >),
  }),
)

const resolves = (value: unknown) => ({
  unwrap: () => Promise.resolve(value),
})
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const scheme: WorkflowSchemeDetailsDto = {
  id: 'scheme-1',
  key: 3,
  name: 'Engineering',
  owner: { key: 'work.item', name: 'Work Item' },
  ownership: WorkflowOwnership.Owned,
  defaultWorkflow: { id: 'standard', key: 1, name: 'Standard' },
  entries: [],
  assignedScopeIds: [],
}

const move = {
  recordType: undefined,
  remap: {
    from: { id: 'standard', key: 1, name: 'Standard' },
    to: { id: 'lean', key: 2, name: 'Lean' },
    entries: [],
    isComplete: true,
    affectedRecordCount: 0,
  },
}

const bugEntry = {
  recordType: { id: 'bug', key: 1, name: 'Bug' },
  workflow: { id: 'bug-flow', key: 4, name: 'Bug Flow' },
}

const renderModal = (
  change: SchemeWorkflowChange = { kind: 'default' },
  withScheme: WorkflowSchemeDetailsDto = scheme,
) =>
  render(
    <ChangeSchemeWorkflowModal
      scheme={withScheme}
      change={change}
      onFormComplete={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )

/** Picks Lean as the new default and moves on to the review step. */
const chooseLeanAndReview = async (
  user: ReturnType<typeof userEvent.setup>,
) => {
  await user.click(screen.getByRole('combobox', { name: 'Workflow' }))
  await user.click(await screen.findByTitle('Lean'))
  await user.click(screen.getByRole('button', { name: 'Next' }))
}

describe('ChangeSchemeWorkflowModal', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    changeDefault.mockReturnValue(resolves(0))
    setEntry.mockReturnValue(resolves(3))
    preview = undefined
    previewError = undefined
    workflowsError = undefined
    recordTypesError = undefined
    entryPreviewArgs = undefined
  })

  it('refuses to apply a change that would move records nothing can move', async () => {
    // Arrange
    const user = userEvent.setup()
    preview = {
      assignedScopeCount: 2,
      canMoveRecords: false,
      moves: [move],
      affectedRecordCount: 0,
    }
    renderModal()

    // Act
    await chooseLeanAndReview(user)

    // Assert
    expect(
      screen.getByText(/cannot be moved between workflows by record type yet/),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Apply' })).toBeDisabled()
  })

  it('applies a change to a scheme no scope follows, saying no records move', async () => {
    // Arrange
    const user = userEvent.setup()
    preview = {
      assignedScopeCount: 0,
      canMoveRecords: true,
      moves: [move],
      affectedRecordCount: 0,
    }
    renderModal()

    // Act
    await chooseLeanAndReview(user)
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    // Assert
    expect(
      screen.getByText('No scope follows this scheme yet, so no records move.'),
    ).toBeInTheDocument()
    expect(changeDefault).toHaveBeenCalledWith({
      schemeId: 'scheme-1',
      request: { workflowId: 'lean', decisions: [] },
    })
  })

  it('does not offer the workflow the scheme already defaults to', async () => {
    // Arrange
    const user = userEvent.setup()
    renderModal()

    // Act
    await user.click(screen.getByRole('combobox', { name: 'Workflow' }))

    // Assert
    expect(await screen.findByTitle('Lean')).toBeInTheDocument()
    expect(screen.queryByTitle('Standard')).not.toBeInTheDocument()
  })

  it('removes an entry through the review, sending the type back to the default', async () => {
    // Arrange
    const user = userEvent.setup()
    preview = {
      assignedScopeCount: 0,
      canMoveRecords: true,
      moves: [move],
      affectedRecordCount: 0,
    }
    renderModal(
      { kind: 'remove-entry', recordTypeId: 'bug' },
      { ...scheme, entries: [bugEntry] },
    )

    // Act
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    // Assert
    expect(entryPreviewArgs).toEqual({
      schemeId: 'scheme-1',
      recordTypeId: 'bug',
      workflowId: undefined,
    })
    expect(setEntry).toHaveBeenCalledWith({
      schemeId: 'scheme-1',
      recordTypeId: 'bug',
      request: { workflowId: undefined, decisions: [] },
    })
  })

  it('offers only record types without an entry when adding one', async () => {
    // Arrange
    const user = userEvent.setup()
    renderModal({ kind: 'entry' }, { ...scheme, entries: [bugEntry] })

    // Act
    await user.click(screen.getByRole('combobox', { name: 'Record type' }))

    // Assert
    expect(await screen.findByTitle('Story')).toBeInTheDocument()
    expect(screen.queryByTitle('Bug')).not.toBeInTheDocument()
  })

  it("sends the mapping's choices when records move", async () => {
    // Arrange
    const user = userEvent.setup()
    const status = (id: string, name: string) => ({
      id,
      name,
      category: { id: 2, name: 'Active' },
      alias: 0,
      order: 1,
    })
    preview = {
      assignedScopeCount: 1,
      canMoveRecords: true,
      affectedRecordCount: 5,
      moves: [
        {
          ...move,
          remap: {
            ...move.remap,
            entries: [
              {
                from: status('doing', 'Doing'),
                to: status('active', 'Active'),
                matchedBy: 'Category',
                recordCount: 5,
              },
            ],
          },
        },
      ],
    } as WorkflowSchemeChangePreviewDto
    renderModal()

    // Act
    await chooseLeanAndReview(user)
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    // Assert
    expect(changeDefault).toHaveBeenCalledWith({
      schemeId: 'scheme-1',
      request: {
        workflowId: 'lean',
        decisions: [{ fromStatusId: 'doing', toStatusId: 'active' }],
      },
    })
  })

  it.each(
    failedSubmits(
      'An error occurred while changing the scheme. Please try again.',
    ),
  )(
    'shows a failed change once and stays open: %s',
    async (_, error, toast) => {
      // Arrange
      const user = userEvent.setup()
      changeDefault.mockReturnValue(rejects(error))
      preview = {
        assignedScopeCount: 0,
        canMoveRecords: true,
        moves: [move],
        affectedRecordCount: 0,
      }
      renderModal()

      // Act
      await chooseLeanAndReview(user)
      await user.click(screen.getByRole('button', { name: 'Apply' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(screen.getByRole('button', { name: 'Apply' })).toBeInTheDocument()
    },
  )

  it('shows the messages of a 422 the change has no field for', async () => {
    // Arrange
    const user = userEvent.setup()
    changeDefault.mockReturnValue(
      rejects(
        refused({
          status: 422,
          errors: { Decisions: ['Every status needs a target.'] },
        }),
      ),
    )
    preview = {
      assignedScopeCount: 0,
      canMoveRecords: true,
      moves: [move],
      affectedRecordCount: 0,
    }
    renderModal()

    // Act
    await chooseLeanAndReview(user)
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith('Every status needs a target.'),
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The workflow is a draft.' }),
      'The workflow is a draft.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'The change could not be previewed.',
    ],
  ])('offers Retry for a failed preview: %s', async (_, error, title) => {
    // Arrange
    const user = userEvent.setup()
    previewError = error
    renderModal()
    await chooseLeanAndReview(user)

    // Act
    await user.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText(title)).toBeInTheDocument()
    expect(refetchPreview).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('button', { name: 'Apply' })).toBeDisabled()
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
      screen.getByText('Failed to load the workflows to choose from.'),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('combobox', { name: 'Workflow' }),
    ).not.toBeInTheDocument()
    expect(refetchWorkflows).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
  })

  it('offers Retry when adding an entry and the record types fail to load', async () => {
    // Arrange
    const user = userEvent.setup()
    recordTypesError = refused({ status: 500 })
    renderModal({ kind: 'entry' })

    // Act
    await user.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the record types to choose from.'),
    ).toBeInTheDocument()
    expect(refetchRecordTypes).toHaveBeenCalledTimes(1)
  })

  it('does not need the record types to change an existing entry', () => {
    // Arrange
    recordTypesError = refused({ status: 500 })

    // Act
    renderModal(
      { kind: 'entry', recordTypeId: 'bug' },
      { ...scheme, entries: [bugEntry] },
    )

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
    expect(
      screen.getByRole('combobox', { name: 'Workflow' }),
    ).toBeInTheDocument()
  })
})
