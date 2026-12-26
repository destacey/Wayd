import React from 'react'
import { render, screen } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import userEvent from '@testing-library/user-event'
import IntakeRequestsPage from './page'

vi.mock('@/src/components/common', () => ({
  PageTitle: ({
    title,
    actions,
  }: {
    title: string
    actions?: React.ReactNode
  }) => (
    <header>
      <h1>{title}</h1>
      {actions}
    </header>
  ),
  WaydTooltip: ({ children }: { children: React.ReactNode }) => <>{children}</>,
}))

let mockClaims = new Set<string>()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasPermissionClaim: (claim: string) => mockClaims.has(claim),
  }),
}))

const mockError = vi.fn()

// Only the toasts the page shows; the rest of the message API is unused.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useMessage: (() => ({
      error: mockError,
      success: vi.fn(),
    })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
  }),
)

let mockEmployeeId: string | null = 'e-1'
vi.mock('@/src/hooks', () => ({
  useDocumentTitle: vi.fn(),
  useFeatureFlag: () => ({ isEnabled: false, isLoading: false }),
  useLinkedEmployee: () => ({
    employeeId: mockEmployeeId,
    hasLinkedEmployee: mockEmployeeId !== null,
  }),
}))

vi.mock('@/src/components/hoc', () => ({
  authorizePage: (Component: React.ComponentType<any>) => Component,
  requireFeatureFlag: (Component: React.ComponentType<any>) => Component,
}))

// The grid has a suite of its own; here only what the page hands it matters: the rows, in order, and the
// sort it opens on.
vi.mock('../_components/intake-requests-grid', () => ({
  default: ({
    rightSlot,
    requests,
    initialSorting,
  }: {
    rightSlot?: React.ReactNode
    requests?: { id: string; title: string }[]
    initialSorting?: unknown
  }) => (
    <div
      data-testid="requests-grid"
      data-sorting={JSON.stringify(initialSorting ?? null)}
    >
      {(requests ?? []).map((r) => (
        <span key={r.id} data-testid="row">
          {r.title}
        </span>
      ))}
      {rightSlot}
    </div>
  ),
}))

let mockSearch = new URLSearchParams()
const mockReplace = vi.fn()
vi.mock('next/navigation', () => ({
  useRouter: () => ({ replace: mockReplace }),
  usePathname: () => '/demand-management/requests',
  useSearchParams: () => mockSearch,
}))

let mockDesks: any[] = []
let mockScores: any[] = []
let mockEstimates: any[] = []
const mockRequestsQuery = vi.fn((_args?: unknown) => ({
  currentData: [],
  isFetching: false,
  refetch: vi.fn(),
}))
vi.mock('@/src/store/features/demand-management/demand-management-api', () => ({
  useGetIntakeRequestsQuery: (args: unknown) => mockRequestsQuery(args),
  useGetIntakeRequestScoresQuery: () => ({ currentData: mockScores }),
  useGetIntakeRequestEstimatesQuery: () => ({ currentData: mockEstimates }),
  useGetNeedByBasesQuery: () => ({ data: [] }),
  useGetIntakeDesksQuery: () => ({ data: mockDesks }),
  useGetIntakeChannelsQuery: () => ({ data: [] }),
  useGetIntakeRequestTagCategoriesQuery: () => ({ data: [] }),
  useSearchIntakeRequestTagsQuery: () => ({ data: undefined }),
}))

describe('IntakeRequestsPage', () => {
  beforeEach(() => {
    mockClaims = new Set()
    mockEmployeeId = 'e-1'
    mockRequestsQuery.mockReset()
    mockError.mockClear()
    mockReplace.mockClear()
    mockSearch = new URLSearchParams()
    mockDesks = []
    mockScores = []
    mockEstimates = []
  })

  it('opens on the desks the reader works when the address names no filters', () => {
    // Arrange
    mockDesks = [
      {
        id: 'd-1',
        key: 1,
        name: 'IT',
        members: [
          { employee: { id: 'e-1', key: 1, name: 'Me' }, role: 'Agent' },
        ],
      },
    ]

    // Act
    render(<IntakeRequestsPage />)

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/demand-management/requests?desk=mine',
      { scroll: false },
    )
  })

  it('keeps the filters an address names, and opens everyone else on every open request', () => {
    // Arrange
    mockDesks = [{ id: 'd-1', key: 1, name: 'IT', members: [] }]

    // Act
    render(<IntakeRequestsPage />)

    // Assert
    expect(mockReplace).not.toHaveBeenCalled()
  })

  it('opens on the requests still open', () => {
    // Act
    render(<IntakeRequestsPage />)

    // Assert
    expect(mockRequestsQuery).toHaveBeenLastCalledWith({ openOnly: true })
  })

  it('puts a change of filter in the address', async () => {
    // Arrange
    render(<IntakeRequestsPage />)

    // Act — jsdom matches no breakpoint, so the filters are behind the phone layout's button
    await userEvent.click(screen.getByRole('button', { name: /Filters/ }))
    await userEvent.click(screen.getByText('Everything'))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/demand-management/requests?scope=all',
      { scroll: false },
    )
  })

  it('puts the board layout in the address', async () => {
    // Arrange
    render(<IntakeRequestsPage />)

    // Act
    await userEvent.click(screen.getByTitle('Board'))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/demand-management/requests?view=board',
      { scroll: false },
    )
  })

  it('reads a shared Assigned to me link as anyone for a reader with no employee record', async () => {
    // Arrange
    mockEmployeeId = null
    mockSearch = new URLSearchParams('assignee=me')
    render(<IntakeRequestsPage />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: /Filters/ }))

    // Assert
    expect(screen.getByText('Anyone assigned or not')).toBeInTheDocument()
  })

  it('resets every filter from the reset button', async () => {
    // Arrange
    mockSearch = new URLSearchParams('scope=all&assignee=unassigned')
    render(<IntakeRequestsPage />)
    await userEvent.click(screen.getByRole('button', { name: /Filters/ }))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Reset filters' }))

    // Assert
    expect(mockReplace).toHaveBeenLastCalledWith(
      '/demand-management/requests',
      { scroll: false },
    )
  })

  it('includes closed requests when the address asks for everything', () => {
    // Arrange
    mockSearch = new URLSearchParams('scope=all')

    // Act
    render(<IntakeRequestsPage />)

    // Assert
    expect(mockRequestsQuery).toHaveBeenLastCalledWith({ openOnly: false })
  })

  it('offers no Create Desk, which lives on the Desks page, even to the Demand Management Admin', () => {
    // Arrange
    mockClaims.add('Permissions.IntakeRequests.Administer')
    mockClaims.add('Permissions.DemandManagement.Manage')
    mockEmployeeId = null

    // Act
    render(<IntakeRequestsPage />)

    // Assert
    expect(screen.getByTestId('requests-grid')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Submit a Request' }),
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Create Desk' }),
    ).not.toBeInTheDocument()
  })

  it('offers Submit a Request to a linked employee holding no permission', () => {
    // Arrange — submitting needs only an employee to be the submitter

    // Act
    render(<IntakeRequestsPage />)

    // Assert
    expect(
      screen.getByRole('button', { name: 'Submit a Request' }),
    ).toBeInTheDocument()
  })

  it('withholds Submit a Request from an account with no linked employee', () => {
    // Arrange
    mockEmployeeId = null

    // Act
    render(<IntakeRequestsPage />)

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Submit a Request' }),
    ).not.toBeInTheDocument()
  })

  describe('ranked by score', () => {
    const request = (id: string, key: number) => ({
      id,
      key,
      title: id,
      status: { id: 's-1', name: 'Submitted', category: 'Proposed' },
      desk: { id: 'd-1', key: 1, name: 'IT' },
      requester: { id: 'e-r', key: 1, name: 'Requester' },
      tags: [],
    })
    const score = (requestId: string, value: number) => ({
      requestId,
      value,
      isDeskModel: true,
      scoringModel: { id: 'm-1', key: 1, name: 'WSJF' },
    })

    beforeEach(() => {
      mockRequestsQuery.mockReturnValue({
        currentData: [
          request('unscored', 1),
          request('low', 2),
          request('high', 3),
        ] as any,
        isFetching: false,
        refetch: vi.fn(),
      })
      mockScores = [score('low', 1.6), score('high', 3.3)]
    })

    afterEach(() => {
      mockRequestsQuery.mockReturnValue({
        currentData: [],
        isFetching: false,
        refetch: vi.fn(),
      })
    })

    it('hands the grid the requests highest score first, with no sort of its own', () => {
      // Arrange
      mockSearch = new URLSearchParams('order=score')

      // Act
      render(<IntakeRequestsPage />)

      // Assert
      expect(screen.getAllByTestId('row').map((r) => r.textContent)).toEqual([
        'high',
        'low',
        'unscored',
      ])
      expect(screen.getByTestId('requests-grid')).toHaveAttribute(
        'data-sorting',
        '[]',
      )
    })

    it('leaves the usual order to the grid', () => {
      // Act
      render(<IntakeRequestsPage />)

      // Assert
      expect(screen.getAllByTestId('row').map((r) => r.textContent)).toEqual([
        'unscored',
        'low',
        'high',
      ])
      expect(screen.getByTestId('requests-grid')).toHaveAttribute(
        'data-sorting',
        'null',
      )
    })
  })

  describe('by estimate', () => {
    const request = (id: string, key: number) => ({
      id,
      key,
      title: id,
      status: { id: 's-1', name: 'Submitted', category: 'Proposed' },
      desk: { id: 'd-1', key: 1, name: 'IT' },
      requester: { id: 'e-r', key: 1, name: 'Requester' },
      tags: [],
    })
    const estimate = (requestId: string, value: string, position: number) => ({
      requestId,
      estimate: {
        value,
        position,
        scale: {
          id: 's-1',
          key: 1,
          name: 'T-Shirt Sizes',
          versionId: 'v-1',
          versionNumber: 1,
          isCurrentVersion: true,
        },
      },
    })

    beforeEach(() => {
      mockRequestsQuery.mockReturnValue({
        currentData: [
          request('unsized', 1),
          request('small', 2),
          request('large', 3),
        ] as any,
        isFetching: false,
        refetch: vi.fn(),
      })
      // XL sits after S on the scale, though it sorts before it as text.
      mockEstimates = [estimate('small', 'S', 2), estimate('large', 'XL', 4)]
    })

    afterEach(() => {
      mockRequestsQuery.mockReturnValue({
        currentData: [],
        isFetching: false,
        refetch: vi.fn(),
      })
    })

    it('hands the grid the requests largest estimate first, with no sort of its own', () => {
      // Arrange
      mockSearch = new URLSearchParams('order=estimate')

      // Act
      render(<IntakeRequestsPage />)

      // Assert
      expect(screen.getAllByTestId('row').map((r) => r.textContent)).toEqual([
        'large',
        'small',
        'unsized',
      ])
      expect(screen.getByTestId('requests-grid')).toHaveAttribute(
        'data-sorting',
        '[]',
      )
    })

    it('keeps only the requests still to estimate', () => {
      // Arrange
      mockSearch = new URLSearchParams('estimate=unestimated')

      // Act
      render(<IntakeRequestsPage />)

      // Assert
      expect(screen.getAllByTestId('row').map((r) => r.textContent)).toEqual([
        'unsized',
      ])
    })
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The filter is not valid.' }),
      'The filter is not valid.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to load requests.',
    ],
  ])('says why the list failed to load: %s', (_, error, shown) => {
    // Arrange
    mockRequestsQuery.mockReturnValue({
      currentData: [],
      isFetching: false,
      refetch: vi.fn(),
      error,
    } as any)

    // Act
    render(<IntakeRequestsPage />)

    // Assert
    expect(mockError).toHaveBeenCalledWith(shown)
    expect(mockError).toHaveBeenCalledTimes(1)
  })
})
