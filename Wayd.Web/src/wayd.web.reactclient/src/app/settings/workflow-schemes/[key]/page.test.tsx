import { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { WorkflowSchemeDetailsDto } from '@/src/services/api/wayd.schemas'
import WorkflowSchemeDetailsPage from './page'

// notFound, so a test can see it was called; the router the delete uses.
vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    notFound: vi.fn(),
    useRouter: () => ({ push: vi.fn() }),
  } satisfies Partial<
    Record<keyof typeof import('next/navigation'), unknown>
  > as unknown as Partial<typeof import('next/navigation')>),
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

// Only the permission checks the page makes.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The toasts the delete shows, which these tests never reach.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: vi.fn(), success: vi.fn() }),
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

// The record's frame, reduced to its name, so a test can see the record kept.
vi.mock(import('@/src/components/common/record'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    RecordLayout: ({ record }: { record: { name: string } }) => (
      <h1>{record.name}</h1>
    ),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common/record'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common/record')>),
}))

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the workflow scheme</div>,
}))

const mockRefetch = vi.fn()
let mockSchemeQuery: {
  data?: WorkflowSchemeDetailsDto
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

// The scheme's load, whose state each test chooses.
vi.mock(
  import('@/src/store/features/common/workflow-schemes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetWorkflowSchemeQuery: () => ({
        isLoading: false,
        isFetching: false,
        ...mockSchemeQuery,
        refetch: mockRefetch,
      }),
      useDeleteWorkflowSchemeMutation: () => [vi.fn()],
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

// The page reads its params with use(), which suspends on first render.
const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={null}>
        <WorkflowSchemeDetailsPage params={Promise.resolve({ key: '7' })} />
      </Suspense>,
    ),
  )

describe('WorkflowSchemeDetailsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockSchemeQuery = {}
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockSchemeQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers Retry when the scheme fails to load: %s', async (_, error) => {
    // Arrange
    mockSchemeQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the workflow scheme'),
    ).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).toBeNull()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(notFound).not.toHaveBeenCalled()
  })

  it.each([
    ['the first load', { isLoading: true, isFetching: true }],
    ['a retry', { error: refused({ status: 500 }), isFetching: true }],
  ])('shows the skeleton during %s', async (_, query) => {
    // Arrange
    mockSchemeQuery = query

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the workflow scheme')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })

  it('keeps the scheme, under a banner, when a refetch fails', async () => {
    // Arrange — a reload after a change, failing with the scheme still held
    mockSchemeQuery = {
      data: {
        id: 'ws-3',
        key: 3,
        name: 'Delivery Scheme',
        owner: { key: 'work-item', name: 'Work Item' },
        ownership: 'Owned',
        defaultWorkflow: { id: 'sw-1', key: 1, name: 'Default Flow' },
        entries: [],
        assignedScopeIds: [],
      } satisfies Partial<WorkflowSchemeDetailsDto> as WorkflowSchemeDetailsDto,
      error: refused({ status: 500 }),
    }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Delivery Scheme')).toBeInTheDocument()
    expect(
      screen.getByText(
        'The workflow scheme could not be refreshed, so what is shown may be out of date.',
      ),
    ).toBeInTheDocument()
    expect(
      screen.queryByText('Failed to load the workflow scheme'),
    ).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })
})
