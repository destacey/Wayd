import { Suspense, act } from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import DetailsPage from './page'

const record = {
  id: '11111111-1111-1111-1111-111111111111',
  key: 8,
  name: 'Recorded copy',
}

interface RecordQueryState {
  data?: typeof record
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

let mockRecordQuery: RecordQueryState = {}
const mockRefetch = vi.fn()

vi.mock(
  import('@/src/store/features/product-management/release-packages-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetReleasePackageQuery: (() => ({
      isLoading: false,
      isFetching: false,
      ...mockRecordQuery,
      refetch: mockRefetch,
    })) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useGetReleasePackageQuery,
    useGetReleasePackageStatusHistoryQuery: (() => ({
      data: undefined,
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useGetReleasePackageStatusHistoryQuery,
    useGetReleasePackageWorkflowActionsQuery: (() => ({
      data: undefined,
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useGetReleasePackageWorkflowActionsQuery,
    useGetReleasePackageActivitiesQuery: (() => ({
      data: undefined,
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useGetReleasePackageActivitiesQuery,
    useLazyGetReleasePackageActivitiesQuery: (() => [
      vi.fn(),
    ]) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useLazyGetReleasePackageActivitiesQuery,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/deployments-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetDeploymentsQuery: (() => ({
      data: undefined,
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/deployments-api').useGetDeploymentsQuery,
  }),
)

vi.mock(
  import('@/src/components/common/activities'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useActivityLog:
      (() => ({})) as unknown as typeof import('@/src/components/common/activities').useActivityLog,
  }),
)

vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  notFound: vi.fn() as unknown as typeof import('next/navigation').notFound,
  useRouter: (() => ({
    push: vi.fn(),
    replace: vi.fn(),
  })) as unknown as typeof import('next/navigation').useRouter,
  useSearchParams: (() =>
    new URLSearchParams()) as unknown as typeof import('next/navigation').useSearchParams,
}))

// Only the permission check the page makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: unknown) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
  requireFeatureFlag: ((Component: unknown) =>
    Component) as unknown as typeof import('@/src/components/hoc').requireFeatureFlag,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the release package</div>,
}))

const renderPage = () =>
  act(async () => {
    render(
      <Suspense>
        <DetailsPage params={Promise.resolve({ key: '8' })} />
      </Suspense>,
    )
  })

beforeEach(() => {
  vi.clearAllMocks()
  mockRecordQuery = {}
})

describe('ReleasePackageDetailsPage loading', () => {
  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers a retry for %s, without the server text', async (_case, error) => {
    // Arrange
    mockRecordQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the release package'),
    ).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalled()
    expect(notFound).not.toHaveBeenCalled()
  })

  it('shows the loading skeleton, not the error, while a retry runs', async () => {
    // Arrange — RTK Query reports loading again while retrying a load that
    // never returned data, and keeps the error until it settles.
    mockRecordQuery = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the release package')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockRecordQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it('offers a retry rather than the earlier copy when a refetch fails', async () => {
    // Arrange — the dialogs act on the copy the page shows, so one opened on
    // the copy from before the failure would undo what the refetch was for.
    mockRecordQuery = { data: record, error: refused({ status: 500 }) }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(screen.queryByText('Recorded copy')).not.toBeInTheDocument()
  })

  it('shows the loading skeleton while retrying a failed refetch', async () => {
    // Arrange
    mockRecordQuery = {
      data: record,
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the release package')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('shows the loading skeleton until the release package arrives', async () => {
    // Arrange
    mockRecordQuery = { isLoading: true, isFetching: true }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the release package')).toBeInTheDocument()
  })
})

describe('ReleasePackageDetailsPage Edit Manifest', () => {
  // Enough of an assembled package for the page to render it. Its manifest can be edited until it
  // is released or withdrawn.
  const assembled = {
    ...record,
    version: '2026.38',
    status: { id: 'status-1', name: 'Assembled', category: 'Proposed' },
    components: [],
    releases: [],
  } as unknown as typeof record

  const editManifest = async () => {
    await userEvent.click(screen.getByRole('button', { name: /Actions/ }))
    return (await screen.findByText('Edit Manifest')).closest('li')
  }

  it('offers it on the package as loaded', async () => {
    // Arrange
    mockRecordQuery = { data: assembled }
    await renderPage()

    // Act
    const item = await editManifest()

    // Assert
    expect(item).not.toHaveAttribute('aria-disabled', 'true')
  })

  it('withholds it while the package reloads', async () => {
    // Arrange — the dialog saves every line it opens with, so an earlier copy would undo a change
    // that the reload is about to show.
    mockRecordQuery = { data: assembled, isFetching: true }
    await renderPage()

    // Act
    const item = await editManifest()

    // Assert
    expect(item).toHaveAttribute('aria-disabled', 'true')
  })
})

