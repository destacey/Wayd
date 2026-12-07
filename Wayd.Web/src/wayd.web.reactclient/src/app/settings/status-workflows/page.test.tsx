import { render } from '@testing-library/react'
import type { ItemType } from 'antd/es/menu/interface'
import type { StatusWorkflowListDto } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import StatusWorkflowsPage from './page'

let mockGetItems: ((workflow: StatusWorkflowListDto) => ItemType[]) | undefined
const mockError = vi.fn()
let mockWorkflowsError: unknown

const assignment = (workflowId: string, scopeId?: string) => ({
  id: `a-${workflowId}-${scopeId ?? 'org'}`,
  owner: { key: 'demand.intake-request', name: 'Intake Request' },
  scopeId,
  workflow: { id: workflowId, key: 1, name: workflowId },
})

const mockAssignments = [
  assignment('w-default'),
  assignment('w-board', 'desk-1'),
]

// The grid is not under test: the page hands its rows' actions to the actions column, captured here.
vi.mock(
  import('@/src/components/common/wayd-grid-core'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      createActionsColumn: ({
        getItems,
      }: {
        getItems: (workflow: StatusWorkflowListDto) => ItemType[]
      }) => {
        mockGetItems = getItems
        return { id: 'actions' }
      },
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/common/wayd-grid-core'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/common/wayd-grid-core')
    >),
  }),
)

// Nothing in the grid itself is under test.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      WaydGrid: () => null,
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/wayd-grid'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/wayd-grid')
    >),
  }),
)

// The page title is not under test.
vi.mock(import('@/src/components/common'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    PageTitle: () => null,
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common')>),
}))

// Only the permission checks the page makes.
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

// The document title, which needs no store.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    useDocumentTitle: vi.fn(),
  } satisfies Partial<
    Record<keyof typeof import('@/src/hooks'), unknown>
  > as unknown as Partial<typeof import('@/src/hooks')>),
}))

// The page without its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    authorizePage: (Component: unknown) => Component,
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/hoc'), unknown>
  > as unknown as Partial<typeof import('@/src/components/hoc')>),
}))

// The page's dialogs, which these tests never open.
vi.mock(import('./_components/clone-status-workflow-form'), () => ({
  default: () => <></>,
}))
vi.mock(import('./_components/reassign-workflow-modal'), () => ({
  default: () => <></>,
}))
vi.mock(import('./_components/create-status-workflow-form'), () => ({
  default: () => <></>,
}))

// The workflows and their assignments, whose load each test chooses.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetStatusWorkflowsQuery: () => ({
        data: mockWorkflowsError ? undefined : [],
        isLoading: false,
        error: mockWorkflowsError,
        refetch: vi.fn(),
      }),
      useGetWorkflowAssignmentsQuery: () => ({
        data: mockAssignments,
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

const workflow = (id: string) =>
  ({
    id,
    key: 1,
    name: id,
    isAssigned: true,
  }) satisfies Partial<StatusWorkflowListDto> as StatusWorkflowListDto

describe('StatusWorkflowsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockWorkflowsError = undefined
  })

  it.each([
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while loading status workflows',
    ],
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The owner type is unknown.' }),
      'The owner type is unknown.',
    ],
  ])('says the workflows failed to load: %s', (_, error, toast) => {
    // Arrange
    mockWorkflowsError = error

    // Act
    render(<StatusWorkflowsPage />)

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it('says so once, not again on each failed reload', () => {
    // Arrange
    mockWorkflowsError = refused({ status: 500 })
    const { rerender } = render(<StatusWorkflowsPage />)

    // Act — a reload that fails again brings a new error object
    mockWorkflowsError = refused({ status: 500 })
    rerender(<StatusWorkflowsPage />)

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it('offers Change workflow on the workflow an owner type uses organization-wide', () => {
    // Arrange
    render(<StatusWorkflowsPage />)

    // Act
    const items = mockGetItems!(workflow('w-default'))

    // Assert
    expect(items.map((i) => i?.key)).toContain('change')
  })

  it('does not offer Change workflow on a workflow only one intake desk chose', () => {
    // Arrange — the desk changes it from its own Settings
    render(<StatusWorkflowsPage />)

    // Act
    const items = mockGetItems!(workflow('w-board'))

    // Assert
    expect(items.map((i) => i?.key)).not.toContain('change')
  })
})
