import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { App } from 'antd'
import type { ItemType, MenuItemType } from 'antd/es/menu/interface'
import {
  RecordTypeDto,
  WorkflowOwnership,
  WorkflowSchemeListDto,
} from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import WorkflowSchemesPage from './page'

/** Each grid's row actions, in the order the page builds its columns. */
const mockGetItems: ((row: unknown) => ItemType[])[] = []
const mockError = vi.fn()
const mockDelete = vi.fn()
const mockSetActive = vi.fn()
let mockSchemesError: unknown
let mockRecordTypesError: unknown

// The grids are not under test: the page hands each one's row actions to the
// actions column, captured here.
vi.mock(
  import('@/src/components/common/wayd-grid-core'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      createActionsColumn: ({
        getItems,
      }: {
        getItems: (row: unknown) => ItemType[]
      }) => {
        mockGetItems.push(getItems)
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
vi.mock(import('./_components/record-type-form'), () => ({
  default: () => <></>,
}))
vi.mock(import('./_components/workflow-scheme-form'), () => ({
  default: () => <></>,
}))

// The two lists, whose loads each test chooses, and the delete and toggle.
vi.mock(
  import('@/src/store/features/common/workflow-schemes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetWorkflowSchemesQuery: () => ({
        data: mockSchemesError ? undefined : [],
        error: mockSchemesError,
        isLoading: false,
        refetch: vi.fn(),
      }),
      useGetRecordTypesQuery: () => ({
        data: mockRecordTypesError ? undefined : [],
        error: mockRecordTypesError,
        isLoading: false,
        refetch: vi.fn(),
      }),
      useDeleteWorkflowSchemeMutation: () => [mockDelete],
      useSetRecordTypeActiveMutation: () => [mockSetActive],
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

const scheme = {
  id: 's-1',
  key: 3,
  name: 'Engineering',
  assignedScopeCount: 0,
} satisfies Partial<WorkflowSchemeListDto> as WorkflowSchemeListDto

const recordType = {
  id: 'rt-1',
  name: 'Bug',
  isActive: true,
  ownership: WorkflowOwnership.Owned,
} satisfies Partial<RecordTypeDto> as RecordTypeDto

const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

type MenuInfo = Parameters<NonNullable<MenuItemType['onClick']>>[0]

/** Runs the row action with the given key from a grid's last build. */
const runAction = async (grid: 0 | 1, row: unknown, key: string) => {
  const getItems = mockGetItems[mockGetItems.length - 2 + grid]
  const item = getItems(row).find((i) => i?.key === key) as MenuItemType
  await act(async () => {
    item.onClick?.({ key } satisfies Partial<MenuInfo> as MenuInfo)
  })
}

const renderPage = () =>
  render(
    <App>
      <WorkflowSchemesPage />
    </App>,
  )

describe('WorkflowSchemesPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockGetItems.length = 0
    mockSchemesError = undefined
    mockRecordTypesError = undefined
  })

  it.each([
    [
      'the schemes',
      () => (mockSchemesError = refused({ status: 500 })),
      'Failed to load the workflow schemes.',
    ],
    [
      'the record types',
      () => (mockRecordTypesError = refused({ status: 500 })),
      'Failed to load the record types.',
    ],
  ])('says when %s fail to load', (_, fail, toast) => {
    // Arrange
    fail()

    // Act
    renderPage()

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it('says so once, not again on each failed reload', () => {
    // Arrange
    mockSchemesError = refused({ status: 500 })
    const { rerender } = renderPage()

    // Act — a reload that fails again brings a new error object
    mockSchemesError = refused({ status: 500 })
    rerender(
      <App>
        <WorkflowSchemesPage />
      </App>,
    )

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it.each([
    [
      'a 409 shows its detail',
      refused({ status: 409, detail: 'A scope follows it.' }),
      'A scope follows it.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while deleting the workflow scheme.',
    ],
  ])('shows a failed delete once: %s', async (_, error, toast) => {
    // Arrange
    mockDelete.mockReturnValue(rejects(error))
    renderPage()
    await runAction(0, scheme, 'delete')

    // Act
    await userEvent.click(await screen.findByRole('button', { name: 'Delete' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockDelete).toHaveBeenCalledWith('s-1')
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'Schemes still use it.' }),
      'Schemes still use it.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while updating the record type.',
    ],
  ])('shows a failed deactivate once: %s', async (_, error, toast) => {
    // Arrange
    mockSetActive.mockReturnValue(rejects(error))
    renderPage()

    // Act
    await runAction(1, recordType, 'active')

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSetActive).toHaveBeenCalledWith({ id: 'rt-1', isActive: false })
  })
})
