import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import DeliveryPage from './page'

interface QueryState {
  data?: unknown
  currentData?: unknown
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
  isError?: boolean
}

let mockOverview: QueryState
let mockRecent: QueryState
const mockOverviewArgs = vi.fn()
const refetchOverview = vi.fn()
const refetchRecent = vi.fn()

const overview = {
  scope: { product: undefined, releasableNodeCount: 2 },
  frequency: { count: 0 },
  cutToReleased: {},
  activity: [],
}

vi.mock(
  import('@/src/store/features/product-management/delivery-overview-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetDeliveryOverviewQuery: ((args: unknown) => {
      mockOverviewArgs(args)
      return {
        isLoading: false,
        isFetching: false,
        ...mockOverview,
        refetch: refetchOverview,
      }
    }) as unknown as typeof import('@/src/store/features/product-management/delivery-overview-api').useGetDeliveryOverviewQuery,
    useGetRecentDeliveryEventsQuery: (() => ({
      isLoading: false,
      isFetching: false,
      isError: false,
      ...mockRecent,
      refetch: refetchRecent,
    })) as unknown as typeof import('@/src/store/features/product-management/delivery-overview-api').useGetRecentDeliveryEventsQuery,
  }),
)

// The tiles, heatmap and feed have their own suites; here only whether they are shown matters.
vi.mock(import('./_components'), () => ({
  DeliveryOverviewTiles: (() => (
    <div>Overview tiles</div>
  )) as unknown as typeof import('./_components').DeliveryOverviewTiles,
  RecentDeliveryActivity: (() => (
    <div>Recent feed</div>
  )) as unknown as typeof import('./_components').RecentDeliveryActivity,
  VersionActivity: (() =>
    null) as unknown as typeof import('./_components').VersionActivity,
  VersionActivityLegend: (() =>
    null) as unknown as typeof import('./_components').VersionActivityLegend,
}))

// The picker loads the product tree, which this page's tests do not supply.
vi.mock(import('../_components'), async (importOriginal) => ({
  ...(await importOriginal()),
  ProductTreeSelect: (() =>
    null) as unknown as typeof import('../_components').ProductTreeSelect,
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
  mockOverview = { data: overview }
  mockRecent = { data: [] }
})

describe('DeliveryPage', () => {
  it('shows the overview and the recent feed', () => {
    // Arrange / Act
    render(<DeliveryPage />)

    // Assert
    expect(screen.getByText('Overview tiles')).toBeInTheDocument()
    expect(screen.getByText('Recent feed')).toBeInTheDocument()
  })

  it('asks for the window ending on the new day once midnight passes', () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    render(<DeliveryPage />)
    const before = mockOverviewArgs.mock.calls.at(-1)![0]

    // Act
    passMidnight()

    // Assert
    expect(before).toMatchObject({ from: '2026-02-25', to: '2026-03-10' })
    expect(mockOverviewArgs.mock.calls.at(-1)![0]).toMatchObject({
      from: '2026-02-26',
      to: '2026-03-11',
    })
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])(
    'offers a retry for %s rather than an empty window',
    async (_case, error) => {
      // Arrange
      mockOverview = { error }
      render(<DeliveryPage />)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(
        screen.getByText('Failed to load delivery activity'),
      ).toBeInTheDocument()
      expect(screen.queryByText('Overview tiles')).not.toBeInTheDocument()
      expect(
        screen.queryByText('NullReferenceException'),
      ).not.toBeInTheDocument()
      expect(refetchOverview).toHaveBeenCalled()
    },
  )

  it('shows the loading skeleton while retrying a failed reload', () => {
    // Arrange — a reload that failed keeps the data from before it.
    mockOverview = {
      data: overview,
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    const { container } = render(<DeliveryPage />)

    // Assert
    expect(container.querySelector('.ant-skeleton')).toBeInTheDocument()
    expect(
      screen.queryByText('Failed to load delivery activity'),
    ).not.toBeInTheDocument()
  })

  it('shows the loading skeleton, not the error, while a retry runs', () => {
    // Arrange
    mockOverview = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    const { container } = render(<DeliveryPage />)

    // Assert
    expect(container.querySelector('.ant-skeleton')).toBeInTheDocument()
    expect(
      screen.queryByText('Failed to load delivery activity'),
    ).not.toBeInTheDocument()
  })

  it('offers a retry rather than an empty feed when recent activity fails', async () => {
    // Arrange — an empty feed would read as nothing having happened lately.
    mockRecent = { error: refused({ status: 500 }), isError: true }
    render(<DeliveryPage />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Recent activity could not be loaded.'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Recent feed')).not.toBeInTheDocument()
    expect(refetchRecent).toHaveBeenCalled()
  })

  it('keeps the recent activity Retry up, spinning, while it runs', () => {
    // Arrange
    mockRecent = { error: refused({ status: 500 }), isFetching: true }

    // Act
    render(<DeliveryPage />)

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
    expect(screen.queryByText('Recent feed')).not.toBeInTheDocument()
  })

  it('shows a skeleton rather than an empty feed before it arrives', () => {
    // Arrange — the feed's own empty state says nothing happened lately.
    mockRecent = { isLoading: true, isFetching: true }

    // Act
    const { container } = render(<DeliveryPage />)

    // Assert — the overview has loaded, so the only skeleton is the feed's.
    expect(container.querySelector('.ant-skeleton')).toBeInTheDocument()
    expect(screen.queryByText('Recent feed')).not.toBeInTheDocument()
    expect(
      screen.queryByText('Recent activity could not be loaded.'),
    ).not.toBeInTheDocument()
    expect(screen.getByText('Overview tiles')).toBeInTheDocument()
  })

  it('keeps the feed when a refresh of the same product fails', () => {
    // Arrange — RTK keeps currentData while the arguments are unchanged.
    mockRecent = { data: [], currentData: [], error: refused({ status: 500 }) }

    // Act
    render(<DeliveryPage />)

    // Assert
    expect(screen.getByText('Recent feed')).toBeInTheDocument()
    expect(
      screen.queryByText('Recent activity could not be loaded.'),
    ).not.toBeInTheDocument()
  })

  it("offers a retry, not the last product's feed, when another product's fails", () => {
    // Arrange — data still holds the last product's feed; currentData does not.
    mockRecent = { data: [], error: refused({ status: 500 }) }

    // Act
    render(<DeliveryPage />)

    // Assert
    expect(
      screen.getByText('Recent activity could not be loaded.'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Recent feed')).not.toBeInTheDocument()
  })
})
