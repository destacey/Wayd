import { render as rtlRender, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { App } from 'antd'
import {
  StatusWorkflowDetailsDto,
  TransitionMode,
  WorkflowStatusDto,
  WorkflowOwnership,
} from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import WorkflowStatusesList from './workflow-statuses-list'

const mockRemove = vi.fn()
const mockReorder = vi.fn()
const mockError = vi.fn()

// Only the toasts the list shows.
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

// The edit dialog has its own suite; here only the status it is given matters.
vi.mock(import('./edit-workflow-status-form'), () => ({
  default: (({ status }: { status: WorkflowStatusDto }) => (
    <div>Editing {status.name}</div>
  )) as unknown as typeof import('./edit-workflow-status-form').default,
}))

/** The list reaches for `App.useApp().modal` to confirm a delete. */
const render = (ui: React.ReactElement) => rtlRender(<App>{ui}</App>)

global.ResizeObserver = class {
  observe() {}
  unobserve() {}
  disconnect() {}
} as unknown as typeof ResizeObserver

// The delete and reorder, so each one's result can be chosen.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetWorkflowOwnerTypesQuery: () => ({ data: [] }),
      useRemoveWorkflowStatusMutation: () => [mockRemove],
      useReorderWorkflowStatusesMutation: () => [mockReorder],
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

// Permissions the edit dialogs check when opened.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({
      hasClaim: () => true,
      hasPermissionClaim: () => true,
    }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

const status = (
  id: string,
  name: string,
  order: number,
): WorkflowStatusDto => ({
  id,
  name,
  category: { id: 2, name: 'Active' },
  alias: 0,
  order,
  isRetired: false,
})

const NEW = status('11111111-0000-4000-a000-000000000001', 'New', 1)
const IN_FLIGHT = status('22222222-0000-4000-a000-000000000002', 'In Flight', 2)
const SHIPPED = status('33333333-0000-4000-a000-000000000003', 'Shipped', 3)

const workflow = (
  overrides: Partial<StatusWorkflowDetailsDto> = {},
): StatusWorkflowDetailsDto => ({
  id: '44444444-0000-4000-a000-000000000004',
  key: 7,
  name: 'Release Lifecycle',
  owner: { key: 'Release', name: 'Release' },
  state: 'Draft',
  isSystem: false,
  isAssigned: false,
  statuses: [NEW, IN_FLIGHT, SHIPPED],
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
  canPublish: false,
  canArchive: false,
  ownership: WorkflowOwnership.Owned,
  canReclassify: false,
  canRenameAndReorder: true,
  canDescribe: true,
  warnings: [],
  ...overrides,
})

/** Opens the row menu for a status and returns the visible item labels. */
const openRowMenu = async (statusName: string) => {
  const user = userEvent.setup()
  const row = screen.getByText(statusName).closest('tr')!
  const trigger = row.querySelector<HTMLElement>(
    '[aria-label="Status actions"]',
  )!
  await user.click(trigger)
  return Array.from(document.querySelectorAll('.ant-dropdown-menu-item')).map(
    (el) => el.textContent?.trim(),
  )
}

const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

describe('WorkflowStatusesList', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('gives the edit dialog the status as reloaded, not as opened', async () => {
    // Arrange — the dialog is open when a partly saved edit reloads the workflow
    const { rerender } = render(
      <WorkflowStatusesList canUpdate statusWorkflow={workflow()} />,
    )
    await openRowMenu('New')
    await userEvent.click(screen.getByText('Edit'))
    const renamed = { ...NEW, name: 'Proposed' }

    // Act
    rerender(
      <App>
        <WorkflowStatusesList
          canUpdate
          statusWorkflow={workflow({ statuses: [renamed, IN_FLIGHT, SHIPPED] })}
        />
      </App>,
    )

    // Assert
    expect(screen.getByText('Editing Proposed')).toBeInTheDocument()
  })

  it.each([
    [
      'a 409 shows its detail',
      refused({ status: 409, detail: 'Records hold this status.' }),
      'Records hold this status.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An unexpected error occurred while deleting the status.',
    ],
  ])('shows a failed delete once: %s', async (_, error, toast) => {
    // Arrange
    mockRemove.mockReturnValue(rejects(error))
    render(<WorkflowStatusesList canUpdate statusWorkflow={workflow()} />)
    await openRowMenu('Shipped')
    await userEvent.click(screen.getByText('Delete'))

    // Act
    await userEvent.click(await screen.findByRole('button', { name: 'Delete' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockRemove).toHaveBeenCalledWith({
      workflowId: '44444444-0000-4000-a000-000000000004',
      statusId: SHIPPED.id,
    })
  })

  it.each([
    [
      'a 422 shows its messages',
      refused({
        status: 422,
        errors: { OrderedStatusIds: ['Every status must be listed.'] },
      }),
      'Every status must be listed.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500 }),
      'An error occurred while reordering statuses.',
    ],
  ])('shows a failed move once: %s', async (_, error, toast) => {
    // Arrange
    mockReorder.mockReturnValue(rejects(error))
    render(<WorkflowStatusesList canUpdate statusWorkflow={workflow()} />)
    await openRowMenu('Shipped')

    // Act
    await userEvent.click(screen.getByText('Move Up'))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it('hides the actions column entirely when the workflow cannot be edited', () => {
    // Arrange — a published or system workflow is frozen, so offering row
    // actions that would all fail is worse than offering none.
    render(
      <WorkflowStatusesList
        canUpdate
        statusWorkflow={workflow({
          canEdit: false,
          canRenameAndReorder: false,
          canDescribe: false,
        })}
      />,
    )

    // Assert
    expect(screen.queryByLabelText('Status actions')).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Add Status' }),
    ).not.toBeInTheDocument()
  })

  it('shows the actions column when the workflow can be edited', () => {
    // Arrange / Act
    render(<WorkflowStatusesList canUpdate statusWorkflow={workflow()} />)

    // Assert
    expect(screen.getAllByLabelText('Status actions')).toHaveLength(3)
  })

  it('offers only Edit on a managed workflow, whose statuses keep their order and existence from the sync', async () => {
    // Arrange
    render(
      <WorkflowStatusesList
        canUpdate
        statusWorkflow={workflow({
          canEdit: false,
          canRenameAndReorder: false,
          canDescribe: true,
          state: 'Published',
          ownership: WorkflowOwnership.Managed,
        })}
      />,
    )

    // Act
    const items = await openRowMenu('In Flight')

    // Assert
    expect(items).toEqual(['Edit'])
    expect(
      screen.queryByRole('button', { name: 'Add Status' }),
    ).not.toBeInTheDocument()
  })

  it('hides the actions column on a managed workflow from a user without the Update permission', () => {
    // Arrange / Act
    render(
      <WorkflowStatusesList
        canUpdate={false}
        statusWorkflow={workflow({
          canEdit: false,
          canRenameAndReorder: false,
          canDescribe: true,
          state: 'Published',
          ownership: WorkflowOwnership.Managed,
        })}
      />,
    )

    // Assert
    expect(screen.queryByLabelText('Status actions')).not.toBeInTheDocument()
  })

  it('hides the actions column on a draft from a user without the Update permission', () => {
    // Arrange / Act
    render(
      <WorkflowStatusesList canUpdate={false} statusWorkflow={workflow()} />,
    )

    // Assert
    expect(screen.queryByLabelText('Status actions')).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Add Status' }),
    ).not.toBeInTheDocument()
  })

  it('offers Edit and moving, but not Delete, on a published owned workflow', async () => {
    // Arrange
    render(
      <WorkflowStatusesList
        canUpdate
        statusWorkflow={workflow({
          canEdit: false,
          canRenameAndReorder: true,
          canDescribe: true,
          state: 'Published',
        })}
      />,
    )

    // Act
    const items = await openRowMenu('In Flight')

    // Assert
    expect(items).toEqual(['Edit', 'Move Up', 'Move Down'])
    expect(
      screen.queryByRole('button', { name: 'Add Status' }),
    ).not.toBeInTheDocument()
  })

  it('hides the actions column on a published owned workflow from a user without the Update permission', () => {
    // Arrange / Act
    render(
      <WorkflowStatusesList
        canUpdate={false}
        statusWorkflow={workflow({
          canEdit: false,
          canRenameAndReorder: true,
          canDescribe: true,
          state: 'Published',
        })}
      />,
    )

    // Assert
    expect(screen.queryByLabelText('Status actions')).not.toBeInTheDocument()
  })

  it('hides the actions column on an archived managed workflow', () => {
    // Arrange / Act
    render(
      <WorkflowStatusesList
        canUpdate
        statusWorkflow={workflow({
          canEdit: false,
          canRenameAndReorder: false,
          canDescribe: false,
          state: 'Archived',
          ownership: WorkflowOwnership.Managed,
        })}
      />,
    )

    // Assert
    expect(screen.queryByLabelText('Status actions')).not.toBeInTheDocument()
  })

  it('omits Move Up on the first status', async () => {
    // Arrange
    render(<WorkflowStatusesList canUpdate statusWorkflow={workflow()} />)

    // Act
    const items = await openRowMenu('New')

    // Assert — nothing to swap with above the first row
    expect(items).not.toContain('Move Up')
    expect(items).toContain('Move Down')
  })

  it('omits Move Down on the last status', async () => {
    // Arrange
    render(<WorkflowStatusesList canUpdate statusWorkflow={workflow()} />)

    // Act
    const items = await openRowMenu('Shipped')

    // Assert
    expect(items).toContain('Move Up')
    expect(items).not.toContain('Move Down')
  })

  it('offers both directions on a middle status', async () => {
    // Arrange
    render(<WorkflowStatusesList canUpdate statusWorkflow={workflow()} />)

    // Act
    const items = await openRowMenu('In Flight')

    // Assert
    expect(items).toEqual(
      expect.arrayContaining(['Edit', 'Move Up', 'Move Down', 'Delete']),
    )
  })
})
