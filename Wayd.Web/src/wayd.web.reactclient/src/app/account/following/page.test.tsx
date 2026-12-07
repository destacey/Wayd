import { fireEvent, render, screen } from '@testing-library/react'
import {
  FollowCountsDto,
  FollowedRecordDto,
  FollowSort,
  FollowView,
  LifecycleCategory,
  SortDirection,
} from '@/src/services/api/wayd.schemas'
import FollowingPage, { parseRecord } from './page'
import { asInstant } from '@/src/utils/instant'
import { refused } from '@/src/services/api-response-error-test-utils'

vi.mock('@/src/components/hoc', () => ({
  requireFeatureFlag: (Page: React.ComponentType) => Page,
}))

const mockUseAuth = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => mockUseAuth(),
}))

const mockScreens = vi.fn()
vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    Grid: {
      ...actual.Grid,
      useBreakpoint: () => mockScreens(),
    },
  }
})

const mockPush = vi.fn()
const mockBack = vi.fn()
const mockReplace = vi.fn()
const mockSearchParams = vi.fn()
vi.mock('next/navigation', () => ({
  useRouter: () => ({ push: mockPush, back: mockBack, replace: mockReplace }),
  usePathname: () => '/account/following',
  useSearchParams: () => mockSearchParams(),
}))

const mockUseCounts = vi.fn()
const mockUseFollows = vi.fn()
vi.mock(
  import('@/src/store/features/common/follows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetMyFollowCountsQuery: (...args: unknown[]) => mockUseCounts(...args),
    useGetMyFollowsInfiniteQuery: (...args: unknown[]) =>
      mockUseFollows(...args),
  }),
)

vi.mock('./_components/following-rail', () => ({
  default: ({ onChange }: { onChange: (f: { view: FollowView }) => void }) => (
    <div data-testid="rail">
      <button onClick={() => onChange({ view: FollowView.Closed })}>
        Closed view
      </button>
    </div>
  ),
}))
vi.mock('./_components/following-filter-bar', () => ({
  default: () => <div data-testid="filter-bar" />,
}))
vi.mock('./_components/followed-records-list', () => ({
  default: ({
    records,
    onSelect,
    onSortChange,
    onDirectionChange,
    onRetry,
    isError,
    isRetrying,
  }: {
    records: FollowedRecordDto[]
    onSelect: (r: FollowedRecordDto) => void
    onSortChange: (s: FollowSort) => void
    onDirectionChange: (d: SortDirection) => void
    onRetry: () => void
    isError: boolean
    isRetrying: boolean
  }) => (
    <div data-testid="list">
      {isError && <span>The list failed{isRetrying && ', retrying'}</span>}
      <button onClick={onRetry}>Retry the list</button>
      {records.map((r) => (
        <button key={r.id} onClick={() => onSelect(r)}>
          {r.name}
        </button>
      ))}
      <button onClick={() => onSortChange(FollowSort.Followed)}>
        Sort by followed
      </button>
      <button onClick={() => onDirectionChange(SortDirection.Ascending)}>
        Oldest first
      </button>
    </div>
  ),
}))
vi.mock('./_components/followed-record-detail', () => ({
  default: ({
    ownerId,
    asView,
    onBack,
    onUnfollowed,
  }: {
    ownerId: string
    asView?: boolean
    onBack?: () => void
    onUnfollowed: () => void
  }) => (
    <div data-testid="detail">
      {ownerId}
      {asView ? ' (view)' : ''}
      <button onClick={onUnfollowed}>Unfollowed</button>
      {onBack ? <button onClick={onBack}>Back</button> : null}
    </div>
  ),
}))

const record = (n: number): FollowedRecordDto => ({
  ownerType: 'ppm.project',
  id: `id-${n}`,
  key: `P${n}`,
  name: `Project ${n}`,
  statusName: 'Active',
  lifecycle: LifecycleCategory.Active,
  followedOn: asInstant('2026-10-01T09:00:00Z'),
  isMuted: false,
})

const counts = (total: number): FollowCountsDto => ({
  total,
  types: [{ ownerType: 'ppm.project', displayName: 'Project', count: total }],
  views: [{ view: FollowView.Closed, count: 0 }],
})

const wide = { xs: true, sm: true, md: true, lg: true, xl: true }
const tablet = { xs: true, sm: true, md: true, lg: true, xl: false }
const phone = { xs: true, sm: true, md: false, lg: false, xl: false }

const givenFollows = (total: number) => {
  mockUseCounts.mockReturnValue({
    data: counts(total),
    isLoading: false,
    isError: false,
  })
  mockUseFollows.mockReturnValue({
    data: {
      pages: [{ items: [record(1), record(2), record(3)], totalCount: total }],
    },
    isLoading: false,
    isError: false,
    hasNextPage: false,
    isFetchingNextPage: false,
    fetchNextPage: vi.fn(),
  })
}

/** The arguments the list query was last asked with. */
const lastListQuery = () => mockUseFollows.mock.calls.at(-1)?.[0]

describe('FollowingPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUseAuth.mockReturnValue({ user: { employeeId: 'employee-1' } })
    mockSearchParams.mockReturnValue(new URLSearchParams())
    mockScreens.mockReturnValue(wide)
    givenFollows(47)
  })

  it('shows rail, list and detail on a wide screen, with the first record selected', () => {
    // Arrange & Act
    render(<FollowingPage />)

    // Assert
    expect(screen.getByTestId('rail')).toBeInTheDocument()
    expect(screen.queryByTestId('filter-bar')).not.toBeInTheDocument()
    expect(screen.getByTestId('list')).toBeInTheDocument()
    expect(screen.getByTestId('detail')).toHaveTextContent('id-1')
  })

  it('asks for the newest changes first, then for the sort and order chosen', () => {
    // Arrange
    render(<FollowingPage />)
    expect(lastListQuery()).toEqual(
      expect.objectContaining({
        sort: FollowSort.LastChanged,
        direction: SortDirection.Descending,
      }),
    )

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Sort by followed' }))
    fireEvent.click(screen.getByRole('button', { name: 'Oldest first' }))

    // Assert
    expect(lastListQuery()).toEqual(
      expect.objectContaining({
        sort: FollowSort.Followed,
        direction: SortDirection.Ascending,
      }),
    )
  })

  it('shows the record chosen in the list', () => {
    // Arrange
    render(<FollowingPage />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Project 2' }))

    // Assert
    expect(screen.getByTestId('detail')).toHaveTextContent('id-2')
    expect(mockPush).not.toHaveBeenCalled()
  })

  it('moves to the next record after an unfollow, not back to the top', () => {
    // Arrange
    render(<FollowingPage />)
    fireEvent.click(screen.getByRole('button', { name: 'Project 2' }))

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Unfollowed' }))

    // Assert
    expect(screen.getByTestId('detail')).toHaveTextContent('id-3')
  })

  it('moves to the previous record after unfollowing the last one', () => {
    // Arrange
    render(<FollowingPage />)
    fireEvent.click(screen.getByRole('button', { name: 'Project 3' }))

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Unfollowed' }))

    // Assert
    expect(screen.getByTestId('detail')).toHaveTextContent('id-2')
  })

  it('folds the rail into a filter row beside list and detail on a medium screen', () => {
    // Arrange
    mockScreens.mockReturnValue(tablet)

    // Act
    render(<FollowingPage />)

    // Assert
    expect(screen.queryByTestId('rail')).not.toBeInTheDocument()
    expect(screen.getByTestId('filter-bar')).toBeInTheDocument()
    expect(screen.getByTestId('list')).toBeInTheDocument()
    expect(screen.getByTestId('detail')).toBeInTheDocument()
  })

  it('drops the rail and filter row below ten followed records', () => {
    // Arrange
    givenFollows(9)

    // Act
    render(<FollowingPage />)

    // Assert
    expect(screen.queryByTestId('rail')).not.toBeInTheDocument()
    expect(screen.queryByTestId('filter-bar')).not.toBeInTheDocument()
    expect(screen.getByTestId('list')).toBeInTheDocument()
  })

  it('stops filtering once the filter controls are hidden, so nothing narrows the list unseen', () => {
    // Arrange
    const { rerender } = render(<FollowingPage />)
    fireEvent.click(screen.getByRole('button', { name: 'Closed view' }))
    expect(lastListQuery()).toEqual(
      expect.objectContaining({ view: FollowView.Closed }),
    )

    // Act
    givenFollows(9)
    rerender(<FollowingPage />)

    // Assert
    expect(lastListQuery()).toEqual(
      expect.objectContaining({ view: undefined, ownerTypes: undefined }),
    )
  })

  it('shows only the list on a phone, and opens a record as its own view through the URL', () => {
    // Arrange
    mockScreens.mockReturnValue(phone)
    render(<FollowingPage />)
    expect(screen.queryByTestId('detail')).not.toBeInTheDocument()

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Project 2' }))

    // Assert
    expect(mockPush).toHaveBeenCalledWith(
      `/account/following?record=${encodeURIComponent('ppm.project:id-2')}`,
    )
  })

  it('shows only the detail on a phone when the URL names a record', () => {
    // Arrange
    mockScreens.mockReturnValue(phone)
    mockSearchParams.mockReturnValue(
      new URLSearchParams({ record: 'ppm.project:id-2' }),
    )

    // Act
    render(<FollowingPage />)

    // Assert
    expect(screen.getByTestId('detail')).toHaveTextContent('id-2 (view)')
    expect(screen.queryByTestId('list')).not.toBeInTheDocument()
  })

  it('returns to the list in place, not through history, when the record came from a link', () => {
    // Arrange
    mockScreens.mockReturnValue(phone)
    mockSearchParams.mockReturnValue(
      new URLSearchParams({ record: 'ppm.project:id-2' }),
    )
    render(<FollowingPage />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Back' }))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith('/account/following')
    expect(mockBack).not.toHaveBeenCalled()
  })

  it('goes back through history to a list this page opened the record from', () => {
    // Arrange
    mockScreens.mockReturnValue(phone)
    const { rerender } = render(<FollowingPage />)
    fireEvent.click(screen.getByRole('button', { name: 'Project 2' }))
    mockSearchParams.mockReturnValue(
      new URLSearchParams({ record: 'ppm.project:id-2' }),
    )
    rerender(<FollowingPage />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Back' }))

    // Assert
    expect(mockBack).toHaveBeenCalled()
    expect(mockReplace).not.toHaveBeenCalled()
  })

  it('ignores a URL that names no followable record', () => {
    // Arrange
    mockScreens.mockReturnValue(phone)
    mockSearchParams.mockReturnValue(
      new URLSearchParams({ record: 'ppm.unknown:id-2' }),
    )

    // Act
    render(<FollowingPage />)

    // Assert
    expect(screen.getByTestId('list')).toBeInTheDocument()
    expect(screen.queryByTestId('detail')).not.toBeInTheDocument()
  })

  it('explains following when nothing is followed', () => {
    // Arrange
    givenFollows(0)

    // Act
    render(<FollowingPage />)

    // Assert
    expect(
      screen.getByText(/You are not following anything yet/),
    ).toBeInTheDocument()
    expect(screen.queryByTestId('list')).not.toBeInTheDocument()
  })

  it('explains that following needs a linked employee', () => {
    // Arrange
    mockUseAuth.mockReturnValue({ user: { employeeId: null } })

    // Act
    render(<FollowingPage />)

    // Assert
    expect(
      screen.getByText(/needs your account to be linked to an employee/),
    ).toBeInTheDocument()
  })
})

describe('FollowingPage load failures', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUseAuth.mockReturnValue({ user: { employeeId: 'employee-1' } })
    mockSearchParams.mockReturnValue(new URLSearchParams())
    mockScreens.mockReturnValue(wide)
    givenFollows(47)
  })

  it('offers a retry when the counts fail to load', () => {
    // Arrange
    const refetch = vi.fn()
    mockUseCounts.mockReturnValue({
      data: undefined,
      isLoading: false,
      isFetching: false,
      error: refused({ status: 500 }),
      refetch,
    })
    render(<FollowingPage />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Could not load what you follow.'),
    ).toBeInTheDocument()
    expect(refetch).toHaveBeenCalledTimes(1)
  })

  it('keeps the counts Retry up, spinning, while it runs', () => {
    // Arrange
    mockUseCounts.mockReturnValue({
      data: undefined,
      isLoading: true,
      isFetching: true,
      error: refused({ status: 500 }),
      refetch: vi.fn(),
    })

    // Act
    render(<FollowingPage />)

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('tells the list it failed while a retry runs, so its Retry stays up', () => {
    // Arrange
    mockUseFollows.mockReturnValue({
      ...mockUseFollows(),
      isError: false,
      isLoading: true,
      isFetching: true,
      error: refused({ status: 500 }),
    })

    // Act
    render(<FollowingPage />)

    // Assert
    expect(screen.getByText('The list failed, retrying')).toBeInTheDocument()
  })

  it("retries the list's first page through the list query", () => {
    // Arrange
    const refetch = vi.fn()
    const fetchNextPage = vi.fn()
    mockUseFollows.mockReturnValue({
      ...mockUseFollows(),
      error: refused({ status: 500 }),
      refetch,
      fetchNextPage,
    })
    render(<FollowingPage />)

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Retry the list' }))

    // Assert
    expect(refetch).toHaveBeenCalledTimes(1)
    expect(fetchNextPage).not.toHaveBeenCalled()
  })
})

describe('parseRecord', () => {
  it.each([
    [null],
    [''],
    ['ppm.project'],
    ['ppm.project:'],
    [':id-1'],
    ['ppm.unknown:id-1'],
  ])('refuses %p', (value) => {
    // Arrange, Act & Assert
    expect(parseRecord(value)).toBeUndefined()
  })

  it('reads a known owner type and id', () => {
    // Arrange, Act & Assert
    expect(parseRecord('planning.planning-interval-objective:o-1')).toEqual({
      ownerType: 'planning.planning-interval-objective',
      ownerId: 'o-1',
    })
  })
})
