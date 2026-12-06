import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import RolloutPage from './page'

interface QueryState {
  data?: unknown[]
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

let mockRollout: QueryState
const refetch = vi.fn()

vi.mock(
  import('@/src/store/features/product-management/deployment-environments-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetEnvironmentRolloutQuery: (() => ({
      isLoading: false,
      isFetching: false,
      ...mockRollout,
      refetch,
    })) as unknown as typeof import('@/src/store/features/product-management/deployment-environments-api').useGetEnvironmentRolloutQuery,
  }),
)

// The card has its own suite; here only whether it is shown matters.
vi.mock(import('./_components'), () => ({
  EnvironmentRolloutCard: (({
    environment,
  }: {
    environment: { name: string }
  }) => (
    <div>{environment.name}</div>
  )) as unknown as typeof import('./_components').EnvironmentRolloutCard,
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
  mockRollout = { data: [{ id: 'env-1', name: 'Production' }] }
})

describe('RolloutPage', () => {
  it('shows what each environment is running', () => {
    // Arrange / Act
    render(<RolloutPage />)

    // Assert
    expect(screen.getByText('Production')).toBeInTheDocument()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])(
    'offers a retry for %s rather than saying no environments exist',
    async (_case, error) => {
      // Arrange
      mockRollout = { error }
      render(<RolloutPage />)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(screen.getByText('Failed to load the rollout')).toBeInTheDocument()
      expect(
        screen.queryByText('No environments have been defined.'),
      ).not.toBeInTheDocument()
      expect(
        screen.queryByText('NullReferenceException'),
      ).not.toBeInTheDocument()
      expect(refetch).toHaveBeenCalled()
    },
  )

  it('shows the loading skeleton while retrying a failed reload', () => {
    // Arrange — a reload that failed keeps the data from before it.
    mockRollout = {
      data: [{ id: 'env-1', name: 'Production' }],
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    const { container } = render(<RolloutPage />)

    // Assert
    expect(container.querySelector('.ant-skeleton')).toBeInTheDocument()
    expect(
      screen.queryByText('Failed to load the rollout'),
    ).not.toBeInTheDocument()
  })

  it('shows the loading skeleton, not the error, while a retry runs', () => {
    // Arrange
    mockRollout = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    const { container } = render(<RolloutPage />)

    // Assert
    expect(container.querySelector('.ant-skeleton')).toBeInTheDocument()
    expect(
      screen.queryByText('Failed to load the rollout'),
    ).not.toBeInTheDocument()
  })
})
