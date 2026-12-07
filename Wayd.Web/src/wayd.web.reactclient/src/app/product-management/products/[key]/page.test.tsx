import React, { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { FormInstance } from 'antd'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import ProductDetailsPage from './page'

// The graph canvas measures itself and reads the theme provider, neither of which this page supplies.
// What belongs here is that the Overview places it; the map's own tests cover what it draws.
vi.mock('@/src/components/common/dependency-map/dependency-map', () => ({
  default: () => <div data-testid="dependency-map" />,
}))

// Subscribes to the store for expanded products, which this page's mocked API does not provide.
vi.mock(
  '../../_components/dependency-map/use-expanded-product-dependencies',
  () => ({ useExpandedProductDependencies: () => ({}) }),
)

const product = {
  id: 'product-1',
  key: 7,
  name: 'Storefront Web',
  description: 'The video management surface.',
  externalId: 'acme/storefront-web',
  type: { id: 'type-1', key: 1, name: 'Application' },
  status: { id: 'status-1', name: 'Concept', category: 1, alias: 0 },
  isReleasable: true,
  parent: { id: 'product-0', key: 1, name: 'Storefront Suite' },
  teams: [{ id: 'team-payments', key: 3, name: 'Payments', code: 'PAY' }],
  tags: [
    {
      tagId: 'tag-1',
      tagName: 'ios',
      categoryId: 'cat-1',
      categoryName: 'Platform',
    },
  ],
}

const components = [
  {
    ...product,
    id: 'product-2',
    key: 9,
    name: 'Storefront Web Client',
    parent: { id: 'product-1', key: 7, name: 'Storefront Web' },
    tags: [],
  },
]

const identity = { id: 'product-3', key: 11, name: 'Identity Service' }
const shifts = { id: 'product-4', key: 12, name: 'Storefront Mobile' }
const productRef = { id: product.id, key: product.key, name: product.name }

const dependency = (
  id: string,
  from: typeof productRef,
  to: typeof productRef,
) => ({
  id,
  product: from,
  dependsOnProduct: to,
  strength: 'Hard',
  startsOn: new Date('2026-03-01T00:00:00Z'),
  productPath: [],
  dependsOnProductPath: [],
})

const dependencies = {
  dependsOn: [
    dependency('dependency-1', productRef, identity),
    dependency(
      'dependency-2',
      { id: 'product-2', key: 9, name: 'Storefront Web Client' },
      identity,
    ),
  ],
  usedBy: [dependency('dependency-3', shifts, productRef)],
}

// Its grid has a suite of its own; here only whether the page offers the section matters.
vi.mock('./_components/product-dependencies', () => ({
  default: () => <div data-testid="product-dependencies" />,
}))

vi.mock(import('../_components/product-teams'), async (importOriginal) => ({
  ...(await importOriginal()),
  default: () => <div data-testid="product-team-links" />,
}))

// Payments is on the product itself and on a product beneath it; Atlas only beneath it.
const teamLinks = [
  { product: { id: 'product-1' }, team: { id: 'team-payments' } },
  { product: { id: 'product-2' }, team: { id: 'team-payments' } },
  { product: { id: 'product-2' }, team: { id: 'team-atlas' } },
]

let mockSearchParams = new URLSearchParams()
const mockReplace = vi.fn((url: string) => {
  mockSearchParams = new URLSearchParams(url.split('?')[1] ?? '')
})

// jsdom has no matchMedia, so useBreakpoint reports nothing and RecordLayout
// renders its compact form. Pin a wide viewport so the rail and facts are shown.
vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    Grid: {
      ...actual.Grid,
      useBreakpoint: () => ({ md: true, lg: true, xl: true }),
    },
  }
})

// The markdown renderer and editor have their own suites; plain stand-ins keep this one on the page.
vi.mock('@/src/components/common/markdown', () => ({
  MarkdownRenderer: ({ markdown }: { markdown: string }) => (
    <div data-testid="markdown">{markdown}</div>
  ),
  MarkdownEditor: () => <textarea data-testid="markdown-editor" />,
}))

vi.mock('@/src/components/common/markdown/markdown-editor', () => ({
  default: () => <textarea data-testid="markdown-editor" />,
}))

vi.mock('next/navigation', () => ({
  notFound: vi.fn(),
  usePathname: () => '/product-management/products/7',
  useRouter: () => ({ replace: mockReplace, push: vi.fn() }),
  useSearchParams: () => mockSearchParams,
}))

vi.mock(import('@/src/components/common'), async (importOriginal) => ({
  ...(await importOriginal()),
  // Dividers are rendered as marker elements rather than skipped, so a test can
  // assert how the menu is grouped and not just what it contains.
  PageActions: ({ actionItems = [] }: { actionItems?: any[] }) => (
    <div data-testid="page-actions">
      {actionItems.map((item, index) =>
        item.type === 'divider' ? (
          <hr key={item.key ?? index} data-testid="action-divider" />
        ) : (
          <button key={item.key} type="button" onClick={item.onClick}>
            {item.label}
          </button>
        ),
      )}
    </div>
  ),
}))

/** Permissions the viewer lacks; every other permission is held. */
let mockMissingPermissions: string[] = []

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasClaim: vi.fn(() => true),
    hasPermissionClaim: vi.fn(
      (permission: string) => !mockMissingPermissions.includes(permission),
    ),
  }),
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: vi.fn(), success: vi.fn() }),
}))

// Spread the real module: RecordLayout reaches for useLocalStorageState through
// the same barrel, and replacing it wholesale takes that with it.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
  useModalForm: <TValues,>() => ({
    // The modal stays closed here, so the form needs only these two methods.
    form: {
      setFieldsValue: vi.fn(),
      getFieldValue: vi.fn(),
    } as unknown as FormInstance<TValues>,
    isOpen: false,
    isValid: true,
    isSaving: false,
    handleOk: vi.fn(),
    handleCancel: vi.fn(),
  }),
}))

vi.mock('@/src/components/hoc', () => ({
  authorizePage: (Component: React.ComponentType<any>) => Component,
  requireFeatureFlag: (Component: React.ComponentType<any>) => Component,
}))

/** What the releases and versions queries report; a test replaces one to fail it. */
interface ListQueryState {
  data?: unknown[]
  isLoading: boolean
  isFetching?: boolean
  error?: unknown
}
let mockReleasesQuery: ListQueryState
let mockVersionsQuery: ListQueryState
const mockRefetchReleases = vi.fn()
const mockRefetchVersions = vi.fn()

vi.mock(
  import('@/src/store/features/product-management/versions-api'),
  () =>
    ({
      useGetVersionsQuery: () => ({
        ...mockVersionsQuery,
        refetch: mockRefetchVersions,
      }),
      usePlanVersionMutation: () => [vi.fn()],
      useCutVersionMutation: () => [vi.fn()],
      useMarkVersionReleasedMutation: () => [vi.fn()],
    }) as unknown as typeof import('@/src/store/features/product-management/versions-api'),
)

vi.mock(
  import('@/src/store/features/product-management/releases-api'),
  () =>
    ({
      useGetReleasesQuery: () => ({
        ...mockReleasesQuery,
        refetch: mockRefetchReleases,
      }),
      usePlanReleaseMutation: () => [vi.fn()],
    }) as unknown as typeof import('@/src/store/features/product-management/releases-api'),
)

const mockRefetch = vi.fn()

/** What the product query reports; a test replaces it to fail the load. */
let mockProductQuery: {
  data: typeof product | undefined
  error: unknown
  isLoading: boolean
  isFetching?: boolean
}

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock('./loading', () => ({ default: () => <div>Loading the product</div> }))

vi.mock('@/src/store/features/product-management/products-api', () => ({
  useGetProductQuery: () => ({ ...mockProductQuery, refetch: mockRefetch }),
  useGetProductsQuery: () => ({ data: components, isLoading: false }),
  useGetProductActivitiesQuery: () => ({ data: undefined, isLoading: false }),
  useGetProductDependenciesQuery: () => ({
    data: dependencies,
    isLoading: false,
    refetch: vi.fn(),
  }),
  useAddProductDependencyMutation: () => [vi.fn()],
  useGetProductTeamsQuery: () => ({
    data: teamLinks,
    isLoading: false,
    refetch: vi.fn(),
  }),
  useSetProductTeamsMutation: () => [vi.fn()],
  useLazyGetProductActivitiesQuery: () => [vi.fn()],
  useGetProductStatusOptionsQuery: () => ({ data: [], isLoading: false }),
  useChangeProductStatusMutation: () => [vi.fn()],
  useRetypeProductMutation: () => [vi.fn()],
  useReparentProductMutation: () => [vi.fn()],
  useCreateProductMutation: () => [vi.fn()],
  useUpdateProductMutation: () => [vi.fn()],
  useDeleteProductMutation: () => [vi.fn()],
}))

// The page reads its params with use(), which suspends on first render — so the
// render has to be awaited inside act, or the tree never resolves.
const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={<div>Loading product</div>}>
        <ProductDetailsPage params={Promise.resolve({ key: '7' })} />
      </Suspense>,
    ),
  )

describe('ProductDetailsPage', () => {
  beforeEach(() => {
    mockSearchParams = new URLSearchParams()
    mockMissingPermissions = []
    mockProductQuery = { data: product, error: undefined, isLoading: false }
    mockReleasesQuery = { data: [], isLoading: false }
    mockVersionsQuery = { data: [], isLoading: false }
    mockRefetch.mockClear()
    mockRefetchReleases.mockClear()
    mockRefetchVersions.mockClear()
    vi.mocked(notFound).mockClear()
  })

  it('shows the product name and key', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    expect(await screen.findByText('Storefront Web')).toBeInTheDocument()
    expect(screen.getByText('7')).toBeInTheDocument()
  })

  it('links up to the parent rather than the list', async () => {
    // A component's parent is the more useful way back than the flat list, and
    // it is what makes the hierarchy navigable from either end.
    // Arrange / Act
    await renderPage()

    // Assert
    const parentLink = await screen.findByRole('link', {
      name: 'Storefront Suite',
    })
    expect(parentLink).toHaveAttribute('href', '/product-management/products/1')
  })

  it('offers each guarded change as its own action', async () => {
    // Status, type and parent each carry a rule the API enforces. Folding them
    // into Edit would hide which one refused a change.
    // Arrange / Act
    await renderPage()

    // Assert
    for (const action of [
      'Edit',
      'Change Status',
      'Change Type',
      'Move',
      'Manage Tags',
      'Link Externally',
    ]) {
      expect(await screen.findByText(action)).toBeInTheDocument()
    }
  })

  it('shows the tags in the header, where they are read', async () => {
    // Behind a menu they are invisible until someone goes looking; the header is
    // where a reader already is.
    // Arrange / Act
    await renderPage()

    // Assert
    expect(await screen.findByText('ios')).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Manage tags' }),
    ).toBeInTheDocument()
  })

  it('groups the actions by what a change means', async () => {
    // Record actions, then the three guarded changes, then labels — two dividers
    // between three groups, and none stranded at either edge.
    // Arrange / Act
    await renderPage()

    // Assert
    const menu = await screen.findByTestId('page-actions')
    expect(screen.getAllByTestId('action-divider')).toHaveLength(2)
    expect(menu.firstChild).not.toHaveAttribute('data-testid', 'action-divider')
    expect(menu.lastChild).not.toHaveAttribute('data-testid', 'action-divider')
  })

  it('summarises the child products on the overview', async () => {
    // The tile reads the same query the section does, so it cannot disagree with
    // the list it summarises.
    // Arrange / Act
    await renderPage()

    // Assert
    expect(await screen.findByText('Releasable Products')).toBeInTheDocument()
  })

  it('summarises recent versions on the overview', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    expect(await screen.findByText('Releases (90d)')).toBeInTheDocument()
  })

  it('closes the breadcrumb with the page name, not an ancestor', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    expect(await screen.findByText('Product Details')).toBeInTheDocument()
  })

  it('links back to the products list as the first crumb', async () => {
    // Outermost first: the list, then the parent. Replacing the list with the
    // parent would leave a nested product with no way back to the top.
    await renderPage()

    // Assert
    const listLink = await screen.findByRole('link', { name: 'Products' })
    expect(listLink).toHaveAttribute('href', '/product-management/products')
  })

  it('counts the child products on their section', async () => {
    // Whether a product has parts is the first thing a reader wants; opening an
    // empty section to find out is worse than carrying the count.
    // Arrange / Act
    await renderPage()

    // Assert
    // "Products" appears as a breadcrumb and an overview tile too, so the count
    // is read off the section entry rather than by text alone.
    const sectionEntry = await screen.findByRole('tab', { name: /Products/ })
    expect(sectionEntry).toHaveTextContent('1')
  })

  it('offers adding a child product from the products section', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('section=products')

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Add Product' }),
    ).toBeInTheDocument()
  })

  it('does not offer it on the overview', async () => {
    // sectionActions renders for whichever section is open, so an unconditional
    // action shows up on all of them.
    // Arrange / Act — no ?section=, so Overview is active
    await renderPage()

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Add Product' }),
    ).not.toBeInTheDocument()
  })

  it('offers a Releases section, ahead of the versions beneath it', async () => {
    // What customers were told about this product is the product-side question; versions are the
    // engineering record under it, so the announcement reads first.
    // Arrange / Act
    await renderPage()

    // Assert
    const tabs = await screen.findAllByRole('tab')
    const labels = tabs.map((tab) => tab.textContent ?? '')
    const releasesAt = labels.findIndex((label) => label.includes('Releases'))
    const versionsAt = labels.findIndex((label) => label.includes('Versions'))

    expect(releasesAt).toBeGreaterThan(-1)
    expect(versionsAt).toBeGreaterThan(releasesAt)
  })

  it('counts dependencies in both directions on their section', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    const sectionEntry = await screen.findByRole('tab', {
      name: /Dependencies/,
    })
    expect(sectionEntry).toHaveTextContent('3')
  })

  it('offers adding a dependency from the dependencies section', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('section=dependencies')

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Add Dependency' }),
    ).toBeInTheDocument()
  })

  it('counts each team on the section once, its own and those beneath it', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    const sectionEntry = await screen.findByRole('tab', { name: /Teams/ })
    expect(sectionEntry).toHaveTextContent('2')
  })

  it('offers managing the teams from the teams section', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('section=teams')

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Manage Teams' }),
    ).toBeInTheDocument()
    expect(screen.getByTestId('product-team-links')).toBeInTheDocument()
  })

  it('does not offer managing the teams without permission to view teams', async () => {
    // Arrange — the picker lists teams through the Teams endpoints, so it would open empty
    mockSearchParams = new URLSearchParams('section=teams')
    mockMissingPermissions = ['Permissions.Teams.View']

    // Act
    await renderPage()

    // Assert
    expect(await screen.findByTestId('product-team-links')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Manage Teams' }),
    ).not.toBeInTheDocument()
  })

  it('offers adding a release from the releases section', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('section=releases')

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Add Release' }),
    ).toBeInTheDocument()
  })

  describe('when the product fails to load', () => {
    it.each([
      ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
      ['a network failure', new TypeError('Failed to fetch')],
    ])('offers a retry after %s', async (_, error) => {
      // Arrange
      mockProductQuery = { data: undefined, error, isLoading: false }
      await renderPage()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(screen.getByText('Failed to load the product')).toBeInTheDocument()
      expect(screen.queryByText('NullReferenceException')).toBeNull()
      expect(mockRefetch).toHaveBeenCalledTimes(1)
      expect(notFound).not.toHaveBeenCalled()
    })

    it('shows the loading skeleton, not the error, while a retry runs', async () => {
      // Arrange — RTK Query keeps the error until the retry settles.
      mockProductQuery = {
        data: undefined,
        error: refused({ status: 500 }),
        isLoading: true,
      }

      // Act
      await renderPage()

      // Assert
      expect(screen.getByText('Loading the product')).toBeInTheDocument()
      expect(screen.queryByText('Failed to load the product')).toBeNull()
    })

    it('shows not found for a 404', async () => {
      // Arrange
      mockProductQuery = {
        data: undefined,
        error: refused({ status: 404 }),
        isLoading: false,
      }

      // Act
      await renderPage()

      // Assert
      expect(notFound).toHaveBeenCalled()
    })

    it('offers a retry, not the earlier copy, when a refetch fails', async () => {
      // Arrange — Manage Teams and Manage Tags save from the product shown, so
      // the copy from before the failure must not stay open to edit.
      mockProductQuery = {
        data: product,
        error: refused({ status: 500 }),
        isLoading: false,
      }

      // Act
      await renderPage()

      // Assert
      expect(screen.getByText('Failed to load the product')).toBeInTheDocument()
      expect(
        screen.queryByRole('heading', { name: /Storefront Web/ }),
      ).toBeNull()
    })

    it('shows the loading skeleton while retrying a failed refetch', async () => {
      // Arrange
      mockProductQuery = {
        data: product,
        error: refused({ status: 500 }),
        isLoading: false,
        isFetching: true,
      }

      // Act
      await renderPage()

      // Assert
      expect(screen.getByText('Loading the product')).toBeInTheDocument()
      expect(
        screen.queryByRole('heading', { name: /Storefront Web/ }),
      ).toBeNull()
    })
  })
})

describe('ProductDetailsPage release and version sections', () => {
  beforeEach(() => {
    mockMissingPermissions = []
    mockProductQuery = { data: product, error: undefined, isLoading: false }
    mockReleasesQuery = { data: [], isLoading: false }
    mockVersionsQuery = { data: [], isLoading: false }
    mockRefetchReleases.mockClear()
    mockRefetchVersions.mockClear()
  })

  it.each([
    [
      'releases',
      'The releases could not be loaded.',
      () =>
        (mockReleasesQuery = {
          isLoading: false,
          error: refused({ status: 500 }),
        }),
      () => mockRefetchReleases,
    ],
    [
      'versions',
      'The versions could not be loaded.',
      () =>
        (mockVersionsQuery = {
          isLoading: false,
          error: refused({ status: 500 }),
        }),
      () => mockRefetchVersions,
    ],
  ])(
    'offers a retry when the %s fail, rather than saying there are none',
    async (section, message, fail, refetch) => {
      // Arrange
      fail()
      mockSearchParams = new URLSearchParams(`section=${section}`)
      await renderPage()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(screen.getByText(message)).toBeInTheDocument()
      expect(refetch()).toHaveBeenCalled()
    },
  )

  it('keeps the releases Retry up, spinning, while it runs', async () => {
    // Arrange
    mockReleasesQuery = {
      isLoading: true,
      isFetching: true,
      error: refused({ status: 500 }),
    }
    mockSearchParams = new URLSearchParams('section=releases')

    // Act
    await renderPage()

    // Assert
    expect(
      screen.getByText('The releases could not be loaded.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('keeps the releases when a refresh fails', async () => {
    // Arrange — a reload after a change, failing with the releases still held
    mockReleasesQuery = {
      data: [],
      isLoading: false,
      error: refused({ status: 500 }),
    }
    mockSearchParams = new URLSearchParams('section=releases')

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Add Release' }),
    ).toBeInTheDocument()
    expect(
      screen.queryByText('The releases could not be loaded.'),
    ).not.toBeInTheDocument()
  })
})
