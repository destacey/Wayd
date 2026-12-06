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
}))

// The page is wrapped for its permission; this suite is about its load states.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: (<T,>(Component: T) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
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
let mockWorkspaceQuery: {
  data?: unknown
  error?: unknown
  isFetching?: boolean
}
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

  it('shows the retry as loading while the workspace reloads', async () => {
    // Arrange
    mockWorkspaceQuery = { error: problem(500), isFetching: true }

    // Act
    await renderPage()

    // Assert
    expect(await screen.findByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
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
