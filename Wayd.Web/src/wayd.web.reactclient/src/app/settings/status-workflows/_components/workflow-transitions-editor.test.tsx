import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  StatusCategory,
  StatusWorkflowDetailsDto,
  TransitionConditionKind,
  TransitionMode,
  WorkflowStatusDto,
  WorkflowOwnership,
} from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import WorkflowTransitionsEditor from './workflow-transitions-editor'

const setTransitionMode = vi.fn()
const setTransitions = vi.fn()
const mockError = vi.fn()

// Only the toasts the editor shows.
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

// The two saves, so each one's result can be chosen.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useSetWorkflowTransitionModeMutation: () => [
        setTransitionMode,
        { isLoading: false },
      ],
      useSetWorkflowTransitionsMutation: () => [
        setTransitions,
        { isLoading: false },
      ],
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

const resolves = () => ({ unwrap: () => Promise.resolve(null) })
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const status = (
  id: string,
  name: string,
  category: StatusCategory,
  order: number,
): WorkflowStatusDto => ({
  id,
  name,
  category: { id: 0, name: category },
  alias: 0,
  order,
  isRetired: false,
})

const CONCEPT = '11111111-0000-4000-a000-000000000001'
const ACTIVE = '11111111-0000-4000-a000-000000000002'
const RETIRED = '11111111-0000-4000-a000-000000000003'

const workflow = (
  overrides: Partial<StatusWorkflowDetailsDto> = {},
): StatusWorkflowDetailsDto => ({
  id: '44444444-0000-4000-a000-000000000004',
  key: 7,
  name: 'Gated Lifecycle',
  owner: { key: 'product.product', name: 'Product' },
  state: 'Draft',
  isSystem: false,
  isAssigned: false,
  // Out of order on purpose: the grid follows the workflow's order.
  statuses: [
    status(RETIRED, 'Retired', StatusCategory.Done, 3),
    status(CONCEPT, 'Concept', StatusCategory.Proposed, 1),
    status(ACTIVE, 'Active', StatusCategory.Active, 2),
  ],
  transitionMode: TransitionMode.Restricted,
  transitions: [
    { id: 't1', fromStatusId: CONCEPT, toStatusId: ACTIVE, conditions: [] },
  ],
  availableConditions: [TransitionConditionKind.RequiresReason],
  declaredMoves: [],
  supportsRestrictedTransitions: true,
  transitionIssues: [],
  missingRequiredAliases: [],
  missingRequiredCategories: [],
  misfiledAliases: [],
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

describe('WorkflowTransitionsEditor', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    setTransitionMode.mockReturnValue(resolves())
    setTransitions.mockReturnValue(resolves())
  })

  it('says an any-to-any workflow allows any move, with no grid', () => {
    // Arrange
    const anyToAny = workflow({
      transitionMode: TransitionMode.AnyToAny,
      transitions: [],
    })

    // Act
    render(<WorkflowTransitionsEditor statusWorkflow={anyToAny} canUpdate />)

    // Assert
    expect(
      screen.getByText('This workflow allows any move'),
    ).toBeInTheDocument()
    expect(screen.queryAllByRole('checkbox')).toHaveLength(0)
  })

  it('checks exactly the moves a restricted workflow allows', () => {
    // Arrange & Act
    render(<WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />)

    // Assert
    expect(screen.getByLabelText('Concept to Active')).toBeChecked()
    expect(screen.getByLabelText('Concept to Retired')).not.toBeChecked()
    expect(screen.getByLabelText('Active to Retired')).not.toBeChecked()
    expect(screen.queryByLabelText('Concept to Concept')).toBeNull()
    expect(screen.getAllByRole('checkbox')).toHaveLength(6)
  })

  it('saves the whole set with the move added when a box is checked', async () => {
    // Arrange
    const user = userEvent.setup()
    render(<WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />)

    // Act
    await user.click(screen.getByLabelText('Active to Retired'))

    // Assert
    expect(setTransitions).toHaveBeenCalledWith({
      workflowId: '44444444-0000-4000-a000-000000000004',
      request: {
        transitions: [
          { fromStatusId: CONCEPT, toStatusId: ACTIVE, conditions: [] },
          { fromStatusId: ACTIVE, toStatusId: RETIRED, conditions: [] },
        ],
      },
    })
  })

  it('builds each save on the ticks before it, before the workflow is refetched', async () => {
    // Arrange
    // The prop is never refreshed here, as between a save returning and its
    // refetch landing: a set built from it would drop the first tick.
    const user = userEvent.setup()
    render(<WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />)

    // Act
    await user.click(screen.getByLabelText('Active to Retired'))
    await user.click(screen.getByLabelText('Concept to Retired'))

    // Assert
    expect(setTransitions).toHaveBeenLastCalledWith({
      workflowId: '44444444-0000-4000-a000-000000000004',
      request: {
        transitions: [
          { fromStatusId: CONCEPT, toStatusId: ACTIVE, conditions: [] },
          { fromStatusId: ACTIVE, toStatusId: RETIRED, conditions: [] },
          { fromStatusId: CONCEPT, toStatusId: RETIRED, conditions: [] },
        ],
      },
    })
    expect(screen.getByLabelText('Active to Retired')).toBeChecked()
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'Refused.' }),
      'Refused.',
    ],
    [
      'a 422 shows its messages',
      refused({
        status: 422,
        errors: { 'Transitions[0]': ['The move is not allowed.'] },
      }),
      'The move is not allowed.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An unexpected error occurred while saving the transitions.',
    ],
  ])('puts a tick back when the save fails: %s', async (_, error, toast) => {
    // Arrange
    setTransitions.mockReturnValue(rejects(error))
    render(<WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />)

    // Act
    // Inside act: the revert lands after the awaited save, and vitest.setup.dom's
    // MessageChannel stub never flushes an update made outside it.
    await act(async () => {
      fireEvent.click(screen.getByLabelText('Active to Retired'))
    })

    // Assert
    expect(setTransitions).toHaveBeenCalled()
    expect(screen.getByLabelText('Active to Retired')).not.toBeChecked()
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it('saves the whole set without the move when a box is cleared', async () => {
    // Arrange
    const user = userEvent.setup()
    render(<WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />)

    // Act
    await user.click(screen.getByLabelText('Concept to Active'))

    // Assert
    expect(setTransitions).toHaveBeenCalledWith({
      workflowId: '44444444-0000-4000-a000-000000000004',
      request: { transitions: [] },
    })
  })

  it('offers conditions only on allowed moves', () => {
    // Arrange & Act
    render(<WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />)

    // Assert
    expect(
      screen.getByRole('button', { name: 'Conditions on Concept to Active' }),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', {
        name: 'Conditions on Concept to Retired',
      }),
    ).toBeNull()
  })

  it('saves the whole set with a condition added to a move', async () => {
    // Arrange
    const user = userEvent.setup()
    render(<WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />)

    // Act
    await user.click(
      screen.getByRole('button', { name: 'Conditions on Concept to Active' }),
    )
    await user.click(await screen.findByLabelText('Requires a reason'))

    // Assert
    expect(setTransitions).toHaveBeenCalledWith({
      workflowId: '44444444-0000-4000-a000-000000000004',
      request: {
        transitions: [
          {
            fromStatusId: CONCEPT,
            toStatusId: ACTIVE,
            conditions: [TransitionConditionKind.RequiresReason],
          },
        ],
      },
    })
  })

  it('keeps a condition when the next tick lands before the refetch', async () => {
    // Arrange
    const user = userEvent.setup()
    render(<WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />)

    // Act
    await user.click(
      screen.getByRole('button', { name: 'Conditions on Concept to Active' }),
    )
    await user.click(await screen.findByLabelText('Requires a reason'))
    await user.click(screen.getByLabelText('Active to Retired'))

    // Assert
    expect(setTransitions).toHaveBeenLastCalledWith({
      workflowId: '44444444-0000-4000-a000-000000000004',
      request: {
        transitions: [
          {
            fromStatusId: CONCEPT,
            toStatusId: ACTIVE,
            conditions: [TransitionConditionKind.RequiresReason],
          },
          { fromStatusId: ACTIVE, toStatusId: RETIRED, conditions: [] },
        ],
      },
    })
  })

  it('saves the whole set with a condition removed from a move', async () => {
    // Arrange
    const user = userEvent.setup()
    const withReason = workflow({
      transitions: [
        {
          id: 't1',
          fromStatusId: CONCEPT,
          toStatusId: ACTIVE,
          conditions: [TransitionConditionKind.RequiresReason],
        },
      ],
    })
    render(<WorkflowTransitionsEditor statusWorkflow={withReason} canUpdate />)

    // Act
    await user.click(
      screen.getByRole('button', { name: 'Conditions on Concept to Active' }),
    )
    const reason = await screen.findByLabelText('Requires a reason')
    expect(reason).toBeChecked()
    await user.click(reason)

    // Assert
    expect(setTransitions).toHaveBeenCalledWith({
      workflowId: '44444444-0000-4000-a000-000000000004',
      request: {
        transitions: [
          { fromStatusId: CONCEPT, toStatusId: ACTIVE, conditions: [] },
        ],
      },
    })
  })

  it('takes up conditions changed elsewhere when the workflow is refetched', async () => {
    // Arrange
    const user = userEvent.setup()
    const { rerender } = render(
      <WorkflowTransitionsEditor statusWorkflow={workflow()} canUpdate />,
    )

    // Act
    // Same moves, new conditions: a set compared on moves alone would keep the stale copy.
    rerender(
      <WorkflowTransitionsEditor
        statusWorkflow={workflow({
          transitions: [
            {
              id: 't1',
              fromStatusId: CONCEPT,
              toStatusId: ACTIVE,
              conditions: [TransitionConditionKind.RequiresReason],
            },
          ],
        })}
        canUpdate
      />,
    )
    await user.click(
      screen.getByRole('button', { name: 'Conditions on Concept to Active' }),
    )

    // Assert
    expect(await screen.findByLabelText('Requires a reason')).toBeChecked()
  })

  it('lists a held condition that can no longer be added, so it can be removed', async () => {
    // Arrange
    const user = userEvent.setup()
    const withApproval = workflow({
      transitions: [
        {
          id: 't1',
          fromStatusId: CONCEPT,
          toStatusId: ACTIVE,
          conditions: [TransitionConditionKind.RequiresPassedApproval],
        },
      ],
    })
    render(
      <WorkflowTransitionsEditor statusWorkflow={withApproval} canUpdate />,
    )

    // Act
    await user.click(
      screen.getByRole('button', { name: 'Conditions on Concept to Active' }),
    )

    // Assert
    const approval = await screen.findByLabelText('Requires a passed approval')
    expect(approval).toBeChecked()
    expect(approval).toBeEnabled()
  })

  it('shows only the moves with conditions once the grid is locked', () => {
    // Arrange & Act
    render(
      <WorkflowTransitionsEditor
        statusWorkflow={workflow({
          state: 'Published',
          canEdit: false,
          transitions: [
            {
              id: 't1',
              fromStatusId: CONCEPT,
              toStatusId: ACTIVE,
              conditions: [TransitionConditionKind.RequiresReason],
            },
            {
              id: 't2',
              fromStatusId: ACTIVE,
              toStatusId: RETIRED,
              conditions: [],
            },
          ],
        })}
        canUpdate
      />,
    )

    // Assert
    expect(
      screen.getByRole('button', { name: 'Conditions on Concept to Active' }),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Conditions on Active to Retired' }),
    ).toBeNull()
  })

  it('switches the mode', async () => {
    // Arrange
    const user = userEvent.setup()
    const anyToAny = workflow({ transitionMode: TransitionMode.AnyToAny })
    render(<WorkflowTransitionsEditor statusWorkflow={anyToAny} canUpdate />)

    // Act
    await user.click(screen.getByText('Only allowed moves'))

    // Assert
    expect(setTransitionMode).toHaveBeenCalledWith({
      workflowId: '44444444-0000-4000-a000-000000000004',
      request: { mode: TransitionMode.Restricted },
    })
  })

  it('shows a refused mode change once and saves no transitions', async () => {
    // Arrange
    setTransitionMode.mockReturnValue(
      rejects(refused({ status: 409, detail: 'The workflow was published.' })),
    )
    const anyToAny = workflow({ transitionMode: TransitionMode.AnyToAny })
    render(<WorkflowTransitionsEditor statusWorkflow={anyToAny} canUpdate />)

    // Act
    await act(async () => {
      fireEvent.click(screen.getByText('Only allowed moves'))
    })

    // Assert
    expect(mockError).toHaveBeenCalledWith('The workflow was published.')
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(setTransitions).not.toHaveBeenCalled()
  })

  it('locks the grid on a workflow that is no longer a draft', () => {
    // Arrange & Act
    render(
      <WorkflowTransitionsEditor
        statusWorkflow={workflow({ state: 'Published', canEdit: false })}
        canUpdate
      />,
    )

    // Assert
    screen
      .getAllByRole('checkbox')
      .forEach((checkbox) => expect(checkbox).toBeDisabled())
    expect(
      screen.getByText(/Clone this workflow into a draft/),
    ).toBeInTheDocument()
  })

  it('locks the grid without the update permission', () => {
    // Arrange & Act
    render(
      <WorkflowTransitionsEditor
        statusWorkflow={workflow()}
        canUpdate={false}
      />,
    )

    // Assert
    screen
      .getAllByRole('checkbox')
      .forEach((checkbox) => expect(checkbox).toBeDisabled())
  })

  it('names what stops a restricted workflow being published', () => {
    // Arrange & Act
    render(
      <WorkflowTransitionsEditor
        statusWorkflow={workflow({
          transitionIssues: [
            "'Retired' cannot be reached from 'Concept', the initial status.",
          ],
        })}
        canUpdate
      />,
    )

    // Assert
    expect(
      screen.getByText(
        "'Retired' cannot be reached from 'Concept', the initial status.",
      ),
    ).toBeInTheDocument()
  })

  it('explains that an owner type without support always allows any move', () => {
    // Arrange & Act
    render(
      <WorkflowTransitionsEditor
        statusWorkflow={workflow({
          owner: { key: 'test.gadget', name: 'Gadget' },
          transitionMode: TransitionMode.AnyToAny,
          supportsRestrictedTransitions: false,
        })}
        canUpdate
      />,
    )

    // Assert
    expect(
      screen.getByText('Gadget workflows always allow any move.'),
    ).toBeInTheDocument()
  })

  describe('for an owner type that declares its moves', () => {
    // Concept → Active is required; Active → Retired is optional and accepts
    // a reason; Concept → Retired is required but missing from the saved set.
    const declaring = (overrides: Partial<StatusWorkflowDetailsDto> = {}) =>
      workflow({
        owner: { key: 'delivery.version', name: 'Version' },
        availableConditions: [],
        declaredMoves: [
          {
            fromStatusId: CONCEPT,
            toStatusId: ACTIVE,
            actions: ['Cut'],
            isRequired: true,
            acceptedConditions: [],
          },
          {
            fromStatusId: CONCEPT,
            toStatusId: RETIRED,
            actions: ['Mark Released'],
            isRequired: true,
            acceptedConditions: [],
          },
          {
            fromStatusId: ACTIVE,
            toStatusId: RETIRED,
            actions: ['Withdraw'],
            isRequired: false,
            acceptedConditions: [TransitionConditionKind.RequiresReason],
          },
        ],
        ...overrides,
      })

    it('locks a required move the workflow allows, naming the action that makes it', () => {
      // Arrange & Act
      render(
        <WorkflowTransitionsEditor statusWorkflow={declaring()} canUpdate />,
      )

      // Assert
      expect(screen.getByLabelText('Concept to Active')).toBeDisabled()
      expect(
        screen.getByLabelText('Concept to Active is required'),
      ).toBeInTheDocument()
      expect(screen.getByLabelText('Active to Retired')).toBeEnabled()
      expect(
        screen.queryByLabelText('Active to Retired is required'),
      ).toBeNull()
    })

    it('keeps every required move in each set it saves', async () => {
      // Arrange
      const user = userEvent.setup()
      render(
        <WorkflowTransitionsEditor statusWorkflow={declaring()} canUpdate />,
      )

      // Act
      await user.click(screen.getByLabelText('Active to Retired'))

      // Assert
      expect(setTransitions).toHaveBeenCalledWith({
        workflowId: '44444444-0000-4000-a000-000000000004',
        request: {
          transitions: [
            { fromStatusId: CONCEPT, toStatusId: ACTIVE, conditions: [] },
            { fromStatusId: ACTIVE, toStatusId: RETIRED, conditions: [] },
            { fromStatusId: CONCEPT, toStatusId: RETIRED, conditions: [] },
          ],
        },
      })
    })

    it('adds the required moves it lacks when the workflow is restricted', async () => {
      // Arrange
      const anyToAny = declaring({
        transitionMode: TransitionMode.AnyToAny,
        transitions: [],
      })
      render(<WorkflowTransitionsEditor statusWorkflow={anyToAny} canUpdate />)

      // Act
      await act(async () => {
        fireEvent.click(screen.getByText('Only allowed moves'))
      })

      // Assert
      expect(setTransitionMode).toHaveBeenCalledWith({
        workflowId: '44444444-0000-4000-a000-000000000004',
        request: { mode: TransitionMode.Restricted },
      })
      expect(setTransitions).toHaveBeenCalledWith({
        workflowId: '44444444-0000-4000-a000-000000000004',
        request: {
          transitions: [
            { fromStatusId: CONCEPT, toStatusId: ACTIVE, conditions: [] },
            { fromStatusId: CONCEPT, toStatusId: RETIRED, conditions: [] },
          ],
        },
      })
    })

    it('adds nothing when restricting a workflow that already has every required move', async () => {
      // Arrange
      const complete = declaring({
        transitionMode: TransitionMode.AnyToAny,
        transitions: [
          {
            id: 't1',
            fromStatusId: CONCEPT,
            toStatusId: ACTIVE,
            conditions: [],
          },
          {
            id: 't2',
            fromStatusId: CONCEPT,
            toStatusId: RETIRED,
            conditions: [],
          },
        ],
      })
      render(<WorkflowTransitionsEditor statusWorkflow={complete} canUpdate />)

      // Act
      await act(async () => {
        fireEvent.click(screen.getByText('Only allowed moves'))
      })

      // Assert
      expect(setTransitionMode).toHaveBeenCalled()
      expect(setTransitions).not.toHaveBeenCalled()
    })

    it('offers conditions only on a move whose action accepts one', () => {
      // Arrange
      const withWithdraw = declaring({
        transitions: [
          {
            id: 't1',
            fromStatusId: CONCEPT,
            toStatusId: ACTIVE,
            conditions: [],
          },
          {
            id: 't2',
            fromStatusId: ACTIVE,
            toStatusId: RETIRED,
            conditions: [],
          },
        ],
      })

      // Act
      render(
        <WorkflowTransitionsEditor statusWorkflow={withWithdraw} canUpdate />,
      )

      // Assert
      expect(
        screen.queryByRole('button', {
          name: 'Conditions on Concept to Active',
        }),
      ).toBeNull()
      expect(
        screen.getByRole('button', { name: 'Conditions on Active to Retired' }),
      ).toBeInTheDocument()
    })
  })
})
