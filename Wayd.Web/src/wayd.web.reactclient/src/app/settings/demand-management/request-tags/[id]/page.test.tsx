import { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { IntakeRequestTagCategoryDto } from '@/src/services/api/wayd.schemas'
import TagCategoryDetailsPage from './page'

vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  notFound: vi.fn() as unknown as typeof import('next/navigation').notFound,
  useRouter: (() => ({
    push: vi.fn(),
  })) as unknown as typeof import('next/navigation').useRouter,
}))

vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: unknown) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
  requireFeatureFlag: ((Component: unknown) =>
    Component) as unknown as typeof import('@/src/components/hoc').requireFeatureFlag,
}))

// Only the permission check the page makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('../_components'), async (importOriginal) => ({
  ...(await importOriginal()),
  useTagCategoryActions: (() => ({
    getActionItems: () => [],
    dialogs: null,
  })) as unknown as typeof import('../_components').useTagCategoryActions,
}))

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the tag category</div>,
}))

const mockRefetch = vi.fn()
let mockCategoriesQuery: {
  data?: IntakeRequestTagCategoryDto[]
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetIntakeRequestTagCategoriesQuery: (() => ({
      isLoading: false,
      isFetching: false,
      ...mockCategoriesQuery,
      refetch: mockRefetch,
    })) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useGetIntakeRequestTagCategoriesQuery,
  }),
)

// The page reads its params with use(), which suspends on first render.
const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={null}>
        <TagCategoryDetailsPage
          params={Promise.resolve({ id: 'category-1' })}
        />
      </Suspense>,
    ),
  )

describe('TagCategoryDetailsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockCategoriesQuery = {}
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])(
    'offers a retry when the categories fail to load: %s',
    async (_, error) => {
      // Arrange
      mockCategoriesQuery = { error }
      await renderPage()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(
        screen.getByText('Failed to load the tag category'),
      ).toBeInTheDocument()
      expect(screen.queryByText('NullReferenceException')).toBeNull()
      expect(mockRefetch).toHaveBeenCalledTimes(1)
      expect(notFound).not.toHaveBeenCalled()
    },
  )

  it('shows the loading skeleton, not the error, while a retry runs', async () => {
    // Arrange
    mockCategoriesQuery = {
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the tag category')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })

  it('shows not found when the loaded list has no such category', async () => {
    // Arrange
    mockCategoriesQuery = { data: [] }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })
})
