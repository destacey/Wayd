import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  BusinessOrganizationListDto,
  BusinessOrganizationTreeDto,
} from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import BusinessOrganizationsPage from './page'

let mockFlagOn = true
const mockClaims = vi.hoisted(() => new Set<string>())
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasClaim: (_type: string, value: string) => mockClaims.has(value),
    hasPermissionClaim: (claim: string) => mockClaims.has(claim),
  }),
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
}))

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: (name: string) => ({
    isEnabled: mockFlagOn && name === 'business-organizations',
    isLoading: false,
  }),
}))

let mockSearchParams = new URLSearchParams()
const mockReplace = vi.fn()
vi.mock('next/navigation', () => ({
  notFound: () => {
    throw new Error('NEXT_NOT_FOUND')
  },
  usePathname: () => '/organizations/business-organizations',
  useRouter: () => ({ replace: mockReplace, push: vi.fn() }),
  useSearchParams: () => mockSearchParams,
}))

vi.mock('@/src/components/common/markdown', () => ({
  MarkdownEditor: () => null,
}))

const { mockTreeQuery, mockListQuery } = vi.hoisted(() => ({
  mockTreeQuery: vi.fn(),
  mockListQuery: vi.fn(),
}))
vi.mock(
  import('@/src/store/features/organizations/business-organizations-api'),
  () =>
    ({
      useGetBusinessOrganizationTreeQuery: mockTreeQuery,
      useGetBusinessOrganizationsQuery: mockListQuery,
    }) as unknown as typeof import('@/src/store/features/organizations/business-organizations-api'),
)

const TREE: BusinessOrganizationTreeDto = {
  asAt: asCalendarDate('2026-12-22'),
  maxLevels: 7,
  organizations: [
    { id: 'company', key: 1, code: 'ACME', name: 'Acme', level: 1 },
    {
      id: 'retail',
      key: 2,
      code: 'RETAIL',
      name: 'Retail',
      levelLabel: 'Division',
      parentId: 'company',
      level: 2,
    },
  ],
}

const LIST: BusinessOrganizationListDto[] = [
  {
    id: 'closed',
    key: 3,
    code: 'CLOSED',
    name: 'Closed Division',
    isRoot: false,
    state: 'Ended',
  },
]

const renderPage = () =>
  act(async () => {
    render(<BusinessOrganizationsPage />)
  })

describe('BusinessOrganizationsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockFlagOn = true
    mockSearchParams = new URLSearchParams()
    mockClaims.clear()
    mockClaims.add('Permissions.BusinessOrganizations.View')
    mockTreeQuery.mockReturnValue({ currentData: TREE, refetch: vi.fn() })
    mockListQuery.mockReturnValue({ data: LIST, refetch: vi.fn() })
  })

  it("opens on the server's today, each organization beneath its parent", async () => {
    // Act
    await renderPage()

    // Assert
    expect(mockTreeQuery).toHaveBeenCalledWith(undefined, { skip: false })
    expect(screen.getByRole('textbox', { name: 'As at' })).toHaveValue(
      '2026-12-22',
    )
    expect(screen.getByRole('button', { name: 'Collapse Acme' })).toBeVisible()
    expect(screen.getByRole('link', { name: 'Retail' })).toHaveAttribute(
      'href',
      '/organizations/business-organizations/2',
    )
  })

  it('shows the tree of the day in the URL, and offers the way back to today', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('asAt=2027-04-01')
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Back to today' }))

    // Assert
    expect(mockTreeQuery).toHaveBeenCalledWith('2027-04-01', { skip: false })
    expect(mockReplace).toHaveBeenCalledWith(
      '/organizations/business-organizations',
      { scroll: false },
    )
  })

  it.each(['yesterday', '2026-02-31', '2026-13-01'])(
    'reads today for %s, which is not a day',
    async (asAt) => {
      // Arrange
      mockSearchParams = new URLSearchParams({ asAt })

      // Act
      await renderPage()

      // Assert
      expect(mockTreeQuery).toHaveBeenCalledWith(undefined, { skip: false })
    },
  )

  it('puts a chosen day in the URL', async () => {
    // Arrange
    await renderPage()
    const input = screen.getByRole('textbox', { name: 'As at' })

    // Act
    await userEvent.clear(input)
    await userEvent.type(input, '2027-04-01{Enter}')

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/organizations/business-organizations?asAt=2027-04-01',
      { scroll: false },
    )
  })

  it("does not show another day's rows while the chosen day loads", async () => {
    // Arrange
    mockTreeQuery.mockReturnValue({
      data: TREE,
      currentData: undefined,
      refetch: vi.fn(),
    })

    // Act
    await renderPage()

    // Assert
    expect(screen.queryByText('Retail')).not.toBeInTheDocument()
  })

  it('lists organizations outside the tree', async () => {
    // Arrange
    await renderPage()

    // Act
    await userEvent.click(screen.getByTitle('List view'))

    // Assert
    expect(
      screen.getByRole('link', { name: 'Closed Division' }),
    ).toBeInTheDocument()
    expect(mockListQuery).toHaveBeenLastCalledWith(
      { includeEnded: false },
      { skip: false },
    )
    expect(
      screen.queryByRole('textbox', { name: 'As at' }),
    ).not.toBeInTheDocument()
  })

  it('lists ended organizations on request', async () => {
    // Arrange
    await renderPage()
    await userEvent.click(screen.getByTitle('List view'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'control' }))
    await userEvent.click(await screen.findByText('Include Ended'))

    // Assert
    expect(mockListQuery).toHaveBeenLastCalledWith(
      { includeEnded: true },
      { skip: false },
    )
  })

  it('is not found when the feature is off', async () => {
    // Arrange
    mockFlagOn = false
    vi.spyOn(console, 'error').mockImplementation(() => {})

    // Act / Assert
    await expect(renderPage()).rejects.toThrow('NEXT_NOT_FOUND')
    expect(mockTreeQuery).not.toHaveBeenCalled()
  })

  it('offers a retry when the tree fails to load', async () => {
    // Arrange
    mockTreeQuery.mockReturnValue({
      error: new Error('offline'),
      isFetching: false,
      refetch: vi.fn(),
    })

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })

  it.each([
    [true, 1],
    [false, 0],
  ])('offers Create to a manager: %s', async (canManage, count) => {
    // Arrange
    if (canManage) mockClaims.add('Permissions.BusinessOrganizations.Manage')

    // Act
    await renderPage()

    // Assert
    expect(
      screen.queryAllByRole('button', { name: 'Create Business Organization' }),
    ).toHaveLength(count)
  })
})
