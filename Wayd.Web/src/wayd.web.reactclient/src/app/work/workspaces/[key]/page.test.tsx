import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { Suspense } from 'react'
import type { ApiResponseError } from '@/src/services/api-response-error'
import WorkspaceDetailsPage from './page'

vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  notFound: vi.fn() as unknown as typeof import('next/navigation').notFound,
  usePathname: (() =>
    '/work/workspaces/AGL') as typeof import('next/navigation').usePathname,
  // RecordLayout reads its section from the URL and navigates with replace.
  useRouter: (() => ({
    replace: vi.fn(),
    push: vi.fn(),
  })) as unknown as typeof import('next/navigation').useRouter,
  useSearchParams: (() =>
    new URLSearchParams()) as unknown as typeof import('next/navigation').useSearchParams,
}))

// The actions menu as plain buttons, so a test can click an item directly.
vi.mock(import('@/src/components/common'), async (importOriginal) => ({
  ...(await importOriginal()),
  PageActions: (({
    actionItems,
  }: {
    actionItems: { key: string; label: string; onClick: () => void }[]
  }) => (
    <div>
      {actionItems.map((item) => (
        <button key={item.key} type="button" onClick={item.onClick}>
          {item.label}
        </button>
      ))}
    </div>
  )) as unknown as typeof import('@/src/components/common').PageActions,
}))

// The page is wrapped for its permission; this suite is about its load states.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: (<T,>(Component: T) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
}))

const mockHasPermissionClaim = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
}))

// The form is covered by its own tests; here it only has to open.
vi.mock('./_components/release-workspace-form', () => ({
  default: () => <div>Release form</div>,
}))

const mockError = vi.fn()
// Only the toasts the page shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: vi.fn(),
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

const mockRefetch = vi.fn()
let mockWorkspaceQuery: { data?: unknown; error?: unknown }
let mockWorkItemsError: unknown
vi.mock(
  import('@/src/store/features/work-management/workspace-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetWorkspaceQuery: (() => ({
      isLoading: false,
      refetch: mockRefetch,
      ...mockWorkspaceQuery,
    })) as unknown as typeof import('@/src/store/features/work-management/workspace-api').useGetWorkspaceQuery,
    useGetWorkItemsQuery: (() => ({
      data: [],
      error: mockWorkItemsError,
      isLoading: false,
      refetch: vi.fn(),
    })) as unknown as typeof import('@/src/store/features/work-management/workspace-api').useGetWorkItemsQuery,
  }),
)

const problem = (status: number, detail?: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/workspaces/AGL',
  headers: {},
  detail,
})

// The page reads its params with use(), which suspends on first render.
const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={<div>Loading workspace</div>}>
        <WorkspaceDetailsPage params={Promise.resolve({ key: 'agl' })} />
      </Suspense>,
    ),
  )

describe('WorkspaceDetailsPage', () => {
  beforeEach(() => {
    vi.mocked(notFound).mockClear()
    mockError.mockClear()
    mockWorkItemsError = undefined
    mockHasPermissionClaim.mockReturnValue(true)
  })

  const workspace = (ownership: 'Managed' | 'Owned') => ({
    id: 'workspace-1',
    key: 'AGL',
    name: 'Agile',
    ownership: { id: ownership === 'Managed' ? 1 : 0, name: ownership },
    workProcess: { id: 1, name: 'Agile Process' },
    isActive: true,
  })

  it('offers Release to Wayd for a synced workspace', async () => {
    // Arrange
    const user = userEvent.setup()
    mockWorkspaceQuery = { data: workspace('Managed') }
    await renderPage()

    // Act
    await user.click(
      await screen.findByRole('button', { name: 'Release to Wayd' }),
    )

    // Assert
    expect(await screen.findByText('Release form')).toBeInTheDocument()
  })

  it('offers no Release for a workspace Wayd owns', async () => {
    // Arrange
    mockWorkspaceQuery = { data: workspace('Owned') }

    // Act
    await renderPage()

    // Assert
    expect(await screen.findByText('Agile')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Release to Wayd' }),
    ).not.toBeInTheDocument()
  })

  it('offers no Release without permission to update workspaces', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)
    mockWorkspaceQuery = { data: workspace('Managed') }

    // Act
    await renderPage()

    // Assert
    expect(await screen.findByText('Agile')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Release to Wayd' }),
    ).not.toBeInTheDocument()
  })

  it('offers a retry when the workspace fails to load', async () => {
    // Arrange
    mockWorkspaceQuery = { error: problem(500, 'NullReferenceException') }

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByText('Failed to load the workspace'),
    ).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).not.toBeInTheDocument()
    expect(notFound).not.toHaveBeenCalled()
  })

  it('loads the workspace again on retry', async () => {
    // Arrange
    mockWorkspaceQuery = { error: new TypeError('Failed to fetch') }
    await renderPage()

    // Act
    await userEvent.click(await screen.findByRole('button', { name: 'Retry' }))

    // Assert
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })

  it('adds no work items toast when the workspace itself failed', async () => {
    // Arrange
    mockWorkspaceQuery = { error: problem(500) }
    mockWorkItemsError = problem(500)

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByText('Failed to load the workspace'),
    ).toBeInTheDocument()
    expect(mockError).not.toHaveBeenCalled()
  })

  it('shows the not-found page for a workspace that does not exist', async () => {
    // Arrange
    mockWorkspaceQuery = { error: problem(404) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
    expect(
      screen.queryByText('Failed to load the workspace'),
    ).not.toBeInTheDocument()
  })
})
