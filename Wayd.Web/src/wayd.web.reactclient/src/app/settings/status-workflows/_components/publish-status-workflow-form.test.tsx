import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  StatusCategory,
  StatusWorkflowDetailsDto,
  TransitionMode,
  WorkflowOwnerTypeDto,
  WorkflowOwnership,
} from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import PublishStatusWorkflowForm from './publish-status-workflow-form'

const publishStatusWorkflow = vi.fn()
const mockError = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)
let ownerTypes: WorkflowOwnerTypeDto[] | undefined

// Only the permission check the hook makes.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the dialog shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: vi.fn() }),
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

// The publish, so its result can be chosen, and the owner types that label categories.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      usePublishStatusWorkflowMutation: () => [publishStatusWorkflow],
      useGetWorkflowOwnerTypesQuery: () => ({ data: ownerTypes }),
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

const workflow = (
  overrides: Partial<StatusWorkflowDetailsDto> = {},
): StatusWorkflowDetailsDto => ({
  id: '44444444-0000-4000-a000-000000000004',
  key: 7,
  name: 'Version Lifecycle',
  owner: { key: 'delivery.version', name: 'Version' },
  state: 'Draft',
  isSystem: false,
  isAssigned: false,
  statuses: [],
  missingRequiredAliases: [],
  missingRequiredCategories: [],
  misfiledAliases: [],
  transitionMode: TransitionMode.AnyToAny,
  transitions: [],
  availableConditions: [],
  declaredMoves: [],
  supportsRestrictedTransitions: false,
  transitionIssues: [],
  canEdit: true,
  canPublish: true,
  canArchive: false,
  ownership: WorkflowOwnership.Owned,
  canReclassify: false,
  canRenameAndReorder: false,
  canDescribe: false,
  warnings: [],
  ...overrides,
})

describe('PublishStatusWorkflowForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    ownerTypes = undefined
  })

  it('names each missing required alias and disables Publish', () => {
    // Arrange
    const draft = workflow({
      missingRequiredAliases: ['Ready', 'Withdrawn'],
      canPublish: false,
    })

    // Act
    render(
      <PublishStatusWorkflowForm
        statusWorkflow={draft}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Assert
    expect(
      screen.getByText('Required meanings are not covered'),
    ).toBeInTheDocument()
    expect(screen.getByText('Ready')).toBeInTheDocument()
    expect(screen.getByText('Withdrawn')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Publish' })).toBeDisabled()
  })

  it('names each transition problem and disables Publish', () => {
    // Arrange
    const draft = workflow({
      transitionMode: TransitionMode.Restricted,
      transitionIssues: [
        "'Sunset' has no transition out of it, so a record that reaches it could not move on.",
      ],
      canPublish: false,
    })

    // Act
    render(
      <PublishStatusWorkflowForm
        statusWorkflow={draft}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Assert
    expect(
      screen.getByText('Transitions would strand a status'),
    ).toBeInTheDocument()
    expect(
      screen.getByText(
        "'Sunset' has no transition out of it, so a record that reaches it could not move on.",
      ),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Publish' })).toBeDisabled()
  })

  it("names a missing category as the workflow's owner type labels it", () => {
    // Arrange
    ownerTypes = [
      {
        key: 'delivery.version',
        displayName: 'Version',
        aliases: [],
        requiredAliases: [],
        requiredCategories: [StatusCategory.Done],
        supportsRestrictedTransitions: false,
        hasRecordTypes: false,
        categoryLabels: [{ category: StatusCategory.Done, label: 'Shipped' }],
      },
    ]
    const draft = workflow({
      missingRequiredCategories: [StatusCategory.Done],
      canPublish: false,
    })

    // Act
    render(
      <PublishStatusWorkflowForm
        statusWorkflow={draft}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Assert
    expect(screen.getByText('Shipped')).toBeInTheDocument()
    expect(screen.queryByText('Done')).not.toBeInTheDocument()
  })

  it('names each missing required category and disables Publish', () => {
    // Arrange
    const draft = workflow({
      missingRequiredCategories: [StatusCategory.Done],
      canPublish: false,
    })

    // Act
    render(
      <PublishStatusWorkflowForm
        statusWorkflow={draft}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Assert
    expect(
      screen.getByText('Required categories are not covered'),
    ).toBeInTheDocument()
    expect(screen.getByText('Done')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Publish' })).toBeDisabled()
  })

  it('names each meaning that needs fixing and disables Publish', () => {
    // Arrange
    const draft = workflow({
      misfiledAliases: [
        "'Shipped': 'Released' belongs under Done, not Active.",
      ],
      canPublish: false,
    })

    // Act
    render(
      <PublishStatusWorkflowForm
        statusWorkflow={draft}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Assert
    expect(screen.getByText('Some meanings need fixing')).toBeInTheDocument()
    expect(
      screen.getByText("'Shipped': 'Released' belongs under Done, not Active."),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Publish' })).toBeDisabled()
  })

  it('publishes a draft that covers every required alias', async () => {
    // Arrange
    publishStatusWorkflow.mockReturnValue({
      unwrap: () => Promise.resolve(null),
    })
    const onFormComplete = vi.fn()
    const user = userEvent.setup()

    render(
      <PublishStatusWorkflowForm
        statusWorkflow={workflow()}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    await user.click(screen.getByRole('button', { name: 'Publish' }))

    // Assert
    expect(
      screen.queryByText('Required meanings are not covered'),
    ).not.toBeInTheDocument()
    expect(publishStatusWorkflow).toHaveBeenCalledWith(workflow().id)
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
  })

  it.each([
    ...failedSubmits(
      'An unexpected error occurred while publishing the status workflow.',
    ),
    // A confirm has no fields to mark, so it shows the messages themselves.
    [
      'a 422 shows its messages',
      refused({
        status: 422,
        errors: { Id: ['The workflow is not a draft.'] },
      }),
      'The workflow is not a draft.',
    ],
  ])('%s once and stays open', async (_, error, toast) => {
    // Arrange
    publishStatusWorkflow.mockReturnValue({
      unwrap: () => Promise.reject(error),
    })
    const onFormComplete = vi.fn()
    render(
      <PublishStatusWorkflowForm
        statusWorkflow={workflow()}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Publish' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('closes without asking when StatusWorkflows.Update is missing', () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)
    const onFormCancel = vi.fn()

    // Act
    render(
      <PublishStatusWorkflowForm
        statusWorkflow={workflow()}
        onFormComplete={vi.fn()}
        onFormCancel={onFormCancel}
      />,
    )

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.StatusWorkflows.Update',
    )
    expect(onFormCancel).toHaveBeenCalledTimes(1)
  })
})
