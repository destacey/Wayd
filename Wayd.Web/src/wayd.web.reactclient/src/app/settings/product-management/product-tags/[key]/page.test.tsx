import { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { ProductTagCategoryDto } from '@/src/services/api/wayd.schemas'
import ProductTagCategoryDetailsPage from './page'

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
  useProductTagCategoryActions: (() => ({
    getActionItems: () => [],
    dialogs: null,
  })) as unknown as typeof import('../_components').useProductTagCategoryActions,
}))

const mockRefetch = vi.fn()
let mockCategoriesQuery: {
  data: ProductTagCategoryDto[] | undefined
  error: unknown
  isLoading: boolean
}

vi.mock(
  import('@/src/store/features/product-management/product-tag-categories-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetProductTagCategoriesQuery: (() => ({
      ...mockCategoriesQuery,
      refetch: mockRefetch,
    })) as unknown as typeof import('@/src/store/features/product-management/product-tag-categories-api').useGetProductTagCategoriesQuery,
  }),
)

// The page reads its params with use(), which suspends on first render.
const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={null}>
        <ProductTagCategoryDetailsPage params={Promise.resolve({ key: '3' })} />
      </Suspense>,
    ),
  )

describe('ProductTagCategoryDetailsPage', () => {
  beforeEach(() => {
    mockRefetch.mockClear()
    vi.mocked(notFound).mockClear()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])(
    'offers a retry when the categories fail to load: %s',
    async (_, error) => {
      // Arrange
      mockCategoriesQuery = { data: undefined, error, isLoading: false }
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

  it('shows not found when the loaded list has no such category', async () => {
    // Arrange
    mockCategoriesQuery = { data: [], error: undefined, isLoading: false }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })
})
