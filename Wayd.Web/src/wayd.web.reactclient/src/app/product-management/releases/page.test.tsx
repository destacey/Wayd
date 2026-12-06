import { render, waitFor } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import ReleasesPage from './page'

let mockReleases: { data?: unknown[]; error?: unknown }
const mockError = vi.fn()

vi.mock(
  import('@/src/store/features/product-management/releases-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetReleasesQuery: (() => ({
      isLoading: false,
      refetch: vi.fn(),
      ...mockReleases,
    })) as unknown as typeof import('@/src/store/features/product-management/releases-api').useGetReleasesQuery,
  }),
)

// Only the toast the page shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: mockError,
    success: vi.fn(),
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the page makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

// The grid and the form have their own suites.
vi.mock(import('./_components'), async (importOriginal) => ({
  ...(await importOriginal()),
  ReleasesGrid: (() =>
    null) as unknown as typeof import('./_components').ReleasesGrid,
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

beforeEach(() => {
  vi.clearAllMocks()
  mockReleases = { data: [] }
})

describe('ReleasesPage', () => {
  it('says nothing when the releases load', () => {
    // Arrange / Act
    render(<ReleasesPage />)

    // Assert
    expect(mockError).not.toHaveBeenCalled()
  })

  it.each([
    [
      'a 500 shows the fallback, not its detail',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to load releases.',
    ],
    [
      'a network failure shows the fallback',
      new TypeError('Failed to fetch'),
      'Failed to load releases.',
    ],
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The filter is not valid.' }),
      'The filter is not valid.',
    ],
  ])('%s', async (_case, error, toast) => {
    // Arrange
    mockReleases = { error }

    // Act
    render(<ReleasesPage />)

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
  })
})
