import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import DeliveryMetricsPage from './page'

interface QueryState {
  data?: unknown
  currentData?: unknown
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
  isError?: boolean
}

let mockMetrics: QueryState
let mockDeployments: QueryState
const refetchMetrics = vi.fn()
const refetchDeployments = vi.fn()

const metrics = {
  deploymentFrequency: {},
  changeFailureRate: {},
  unavailable: [],
}

vi.mock(
  import('@/src/store/features/product-management/delivery-metrics-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetDeliveryMetricsQuery: (() => ({
      isLoading: false,
      isFetching: false,
      ...mockMetrics,
      refetch: refetchMetrics,
    })) as unknown as typeof import('@/src/store/features/product-management/delivery-metrics-api').useGetDeliveryMetricsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/deployments-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetDeploymentsQuery: (() => ({
      isLoading: false,
      isFetching: false,
      isError: false,
      ...mockDeployments,
      refetch: refetchDeployments,
    })) as unknown as typeof import('@/src/store/features/product-management/deployments-api').useGetDeploymentsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/products-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetProductsQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/product-management/products-api').useGetProductsQuery,
  }),
)

// The tiles and the grid have their own suites; here only whether they are shown matters.
vi.mock(import('./_components'), () => ({
  DeliveryMetricTiles: (() => (
    <div>Metric tiles</div>
  )) as unknown as typeof import('./_components').DeliveryMetricTiles,
  UnavailableMetrics: (() =>
    null) as unknown as typeof import('./_components').UnavailableMetrics,
}))

vi.mock(import('../deployments/_components'), async (importOriginal) => ({
  ...(await importOriginal()),
  DeploymentsGrid: (() => (
    <div>Deployments grid</div>
  )) as unknown as typeof import('../deployments/_components').DeploymentsGrid,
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
  mockMetrics = { data: metrics }
  mockDeployments = { data: [] }
})

describe('DeliveryMetricsPage', () => {
  it('shows the measures and the deployments behind them', () => {
    // Arrange / Act
    render(<DeliveryMetricsPage />)

    // Assert
    expect(screen.getByText('Metric tiles')).toBeInTheDocument()
    expect(screen.getByText('Deployments grid')).toBeInTheDocument()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])(
    'offers a retry for %s rather than empty measures',
    async (_case, error) => {
      // Arrange
      mockMetrics = { error }
      render(<DeliveryMetricsPage />)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(
        screen.getByText('Failed to load the delivery metrics'),
      ).toBeInTheDocument()
      expect(screen.queryByText('Metric tiles')).not.toBeInTheDocument()
      expect(
        screen.queryByText('NullReferenceException'),
      ).not.toBeInTheDocument()
      expect(refetchMetrics).toHaveBeenCalled()
    },
  )

  it('shows the loading skeleton while retrying a failed reload', () => {
    // Arrange — a reload that failed keeps the data from before it.
    mockMetrics = {
      data: metrics,
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    const { container } = render(<DeliveryMetricsPage />)

    // Assert
    expect(container.querySelector('.ant-skeleton')).toBeInTheDocument()
    expect(
      screen.queryByText('Failed to load the delivery metrics'),
    ).not.toBeInTheDocument()
  })

  it('shows the loading skeleton, not the error, while a retry runs', () => {
    // Arrange
    mockMetrics = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    const { container } = render(<DeliveryMetricsPage />)

    // Assert
    expect(container.querySelector('.ant-skeleton')).toBeInTheDocument()
    expect(
      screen.queryByText('Failed to load the delivery metrics'),
    ).not.toBeInTheDocument()
  })

  it('offers a retry rather than an empty grid when the deployments fail', async () => {
    // Arrange — an empty grid would read as no deployments in the window.
    mockDeployments = { error: refused({ status: 500 }) }
    render(<DeliveryMetricsPage />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('The deployments in this window could not be loaded.'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Deployments grid')).not.toBeInTheDocument()
    expect(refetchDeployments).toHaveBeenCalled()
  })

  it('keeps the deployments failure up, its Retry spinning, while a retry runs', () => {
    // Arrange
    mockDeployments = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    render(<DeliveryMetricsPage />)

    // Assert
    expect(
      screen.getByText('The deployments in this window could not be loaded.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('keeps the grid when a refresh of the same window fails', () => {
    // Arrange — RTK keeps currentData while the arguments are unchanged.
    mockDeployments = {
      data: [],
      currentData: [],
      error: refused({ status: 500 }),
    }

    // Act
    render(<DeliveryMetricsPage />)

    // Assert
    expect(screen.getByText('Deployments grid')).toBeInTheDocument()
    expect(
      screen.queryByText('The deployments in this window could not be loaded.'),
    ).not.toBeInTheDocument()
  })

  it("offers a retry, not the last window's grid, when another window's fails", () => {
    // Arrange — data still holds the last window's deployments; currentData does not.
    mockDeployments = { data: [], error: refused({ status: 500 }) }

    // Act
    render(<DeliveryMetricsPage />)

    // Assert
    expect(
      screen.getByText('The deployments in this window could not be loaded.'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Deployments grid')).not.toBeInTheDocument()
  })
})
