import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Suspense } from 'react'
import { refused } from '@/src/services/api-response-error-test-utils'
import { BusinessOrganizationDetailsDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import BusinessOrganizationPage from './page'

const mockClaims = vi.hoisted(() => new Set<string>())
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasClaim: (_type: string, value: string) => mockClaims.has(value),
    hasPermissionClaim: (claim: string) => mockClaims.has(claim),
  }),
}))

const mockSuccess = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockSuccess, error: vi.fn() }),
}))

let mockFlagOn = true
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: (name: string) => ({
    isEnabled: mockFlagOn && name === 'business-organizations',
    isLoading: false,
  }),
}))

// jsdom has no matchMedia; a wide viewport renders the section rail as tabs.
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

let mockSearchParams = new URLSearchParams()
const { mockPush, mockNotFound } = vi.hoisted(() => ({
  mockPush: vi.fn(),
  mockNotFound: vi.fn(() => {
    throw new Error('NEXT_NOT_FOUND')
  }),
}))
vi.mock('next/navigation', () => ({
  notFound: mockNotFound,
  usePathname: () => '/organizations/business-organizations/7',
  useRouter: () => ({ replace: vi.fn(), push: mockPush }),
  useSearchParams: () => mockSearchParams,
}))

vi.mock('@/src/components/common/activities', () => ({
  ACTIVITY_LOG_PAGE_SIZE: 50,
  ActivityLogExportButton: () => <button type="button">Export</button>,
  ActivityLogTimeline: () => <div data-testid="activity" />,
  useActivityLog: () => ({ timelineProps: {} }),
}))

vi.mock('@/src/components/common/markdown', () => ({
  MarkdownRenderer: ({ markdown }: { markdown: string }) => <p>{markdown}</p>,
  MarkdownEditor: () => null,
}))

const {
  mockQuery,
  mockTeams,
  mockActivities,
  mockCancelMove,
  mockDelete,
  mockReinstate,
} = vi.hoisted(() => ({
  mockQuery: vi.fn(),
  mockTeams: vi.fn(),
  mockActivities: vi.fn((_arg: unknown, _options: { skip: boolean }) => ({})),
  mockCancelMove: vi.fn(),
  mockDelete: vi.fn(),
  mockReinstate: vi.fn(),
}))
vi.mock(
  import('@/src/store/features/organizations/business-organizations-api'),
  () =>
    ({
      useGetBusinessOrganizationQuery: mockQuery,
      useGetBusinessOrganizationTeamsQuery: mockTeams,
      useGetBusinessOrganizationActivitiesQuery: mockActivities,
      useLazyGetBusinessOrganizationActivitiesQuery: () => [vi.fn()],
      useCancelBusinessOrganizationMoveMutation: () => [mockCancelMove],
      useDeleteBusinessOrganizationMutation: () => [mockDelete],
      useReinstateBusinessOrganizationMutation: () => [mockReinstate],
    }) as unknown as typeof import('@/src/store/features/organizations/business-organizations-api'),
)

const ref = (id: string, key: number, name: string) => ({
  id,
  key,
  name,
  code: id.toUpperCase(),
})
const company = ref('company', 1, 'Acme')
const retail = ref('retail', 2, 'Retail')
const wholesale = ref('wholesale', 3, 'Wholesale')

const stores: BusinessOrganizationDetailsDto = {
  id: 'stores',
  key: 7,
  code: 'STORES',
  name: 'Stores',
  description: 'Runs the shops.',
  levelLabel: 'Department',
  isRoot: false,
  state: 'Active',
  level: 3,
  startsOn: asCalendarDate('2025-01-01'),
  ancestors: [company, wholesale],
  children: [ref('north', 8, 'Northern Stores')],
  parentPeriods: [
    {
      id: 'period-1',
      parent: retail,
      start: asCalendarDate('2025-01-01'),
      end: asCalendarDate('2025-12-31'),
    },
    {
      id: 'period-2',
      parent: wholesale,
      start: asCalendarDate('2026-01-01'),
    },
  ],
  canBeDeleted: false,
}

const showOrganization = (
  overrides: Partial<BusinessOrganizationDetailsDto> = {},
) =>
  mockQuery.mockReturnValue({
    currentData: { ...stores, ...overrides },
    isFetching: false,
  })

const renderPage = async () => {
  const params = Object.assign(Promise.resolve({ key: '7' }), {
    status: 'fulfilled',
    value: { key: '7' },
  })
  await act(async () => {
    render(
      <Suspense fallback={null}>
        <BusinessOrganizationPage params={params} />
      </Suspense>,
    )
  })
}

const openMenu = async () => {
  await userEvent.click(screen.getByRole('button', { name: /Actions/ }))
  return (await screen.findAllByRole('menuitem')).map((i) => i.textContent)
}

describe('BusinessOrganizationPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockFlagOn = true
    mockSearchParams = new URLSearchParams()
    mockClaims.clear()
    mockClaims.add('Permissions.BusinessOrganizations.View')
    mockClaims.add('Permissions.BusinessOrganizations.Manage')
    showOrganization()
    for (const mutation of [mockCancelMove, mockDelete, mockReinstate])
      mutation.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('shows what is above and beneath it today', async () => {
    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Runs the shops.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Wholesale' })).toHaveAttribute(
      'href',
      '/organizations/business-organizations/3',
    )
    expect(
      screen.getByRole('link', { name: 'Northern Stores (NORTH)' }),
    ).toHaveAttribute('href', '/organizations/business-organizations/8')
  })

  it.each([
    [
      'Planned' as const,
      { startsOn: asCalendarDate('2099-01-01') },
      'Not in the tree yet. It starts on Jan 1, 2099.',
    ],
    [
      'Ended' as const,
      { endsOn: asCalendarDate('2026-03-31') },
      'No longer in the tree. Its last day was Mar 31, 2026.',
    ],
  ])(
    'says why a %s organization has no place today',
    async (state, dates, text) => {
      // Arrange
      showOrganization({ state, ...dates, ancestors: [], children: [] })

      // Act
      await renderPage()

      // Assert
      expect(screen.getByText(text)).toBeInTheDocument()
      expect(screen.getByText(state)).toBeInTheDocument()
      expect(screen.queryByText('Above it today')).not.toBeInTheDocument()
    },
  )

  it('offers no actions without permission to manage', async () => {
    // Arrange
    mockClaims.delete('Permissions.BusinessOrganizations.Manage')
    mockSearchParams = new URLSearchParams('section=parent-history')

    // Act
    await renderPage()

    // Assert
    expect(
      screen.queryByRole('button', { name: /actions/i }),
    ).not.toBeInTheDocument()
  })

  it.each([
    [
      'an active one with something beneath it',
      {},
      ['Edit', 'Add Organization Beneath', 'Move', 'End'],
    ],
    [
      'one nothing has been beneath',
      { canBeDeleted: true },
      ['Edit', 'Add Organization Beneath', 'Move', 'End', 'Delete'],
    ],
    [
      'one with a planned end',
      { endsOn: asCalendarDate('2099-01-01') },
      ['Edit', 'Move', 'Correct Last Day', 'Remove Last Day'],
    ],
    [
      'an ended one',
      { state: 'Ended' as const, endsOn: asCalendarDate('2026-03-31') },
      ['Edit', 'Move', 'Correct Last Day', 'Reinstate'],
    ],
    [
      'the top of the tree',
      { isRoot: true, parentPeriods: [], ancestors: [] },
      ['Edit', 'Add Organization Beneath'],
    ],
  ])('offers what can be done to %s', async (_, overrides, expected) => {
    // Arrange
    showOrganization(overrides)
    await renderPage()

    // Act
    const items = await openMenu()

    // Assert
    expect(items).toEqual(expected)
  })

  it('deletes it, naming the parents it had, and returns to the list', async () => {
    // Arrange
    showOrganization({ canBeDeleted: true })
    await renderPage()
    await openMenu()
    await userEvent.click(screen.getByRole('menuitem', { name: 'Delete' }))

    // Act
    await userEvent.click(await screen.findByRole('button', { name: 'Delete' }))

    // Assert
    await waitFor(() =>
      expect(mockPush).toHaveBeenCalledWith(
        '/organizations/business-organizations',
      ),
    )
    expect(mockDelete).toHaveBeenCalledWith({
      id: 'stores',
      parentIds: ['retail', 'wholesale'],
    })
  })

  it('takes back the end of an ended one', async () => {
    // Arrange
    showOrganization({
      state: 'Ended',
      endsOn: asCalendarDate('2026-03-31'),
    })
    await renderPage()
    await openMenu()
    await userEvent.click(screen.getByRole('menuitem', { name: 'Reinstate' }))
    expect(
      await screen.findByText(
        /a new owner has taken over stays with that owner/,
      ),
    ).toBeInTheDocument()

    // Act
    await userEvent.click(
      await screen.findByRole('button', { name: 'Reinstate' }),
    )

    // Assert
    await waitFor(() => expect(mockReinstate).toHaveBeenCalledWith('stores'))
  })

  it('offers to cancel a move, but not the parent it started beneath', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('section=parent-history')
    await renderPage()
    const [first, second] = screen.getAllByRole('button', {
      name: 'Parent period actions',
    })
    await userEvent.click(first)
    expect(
      (await screen.findAllByRole('menuitem')).map((i) => i.textContent),
    ).toEqual(['Correct'])
    await userEvent.click(second)
    await userEvent.click(
      await screen.findByRole('menuitem', { name: 'Cancel Move' }),
    )

    // Act
    expect(
      await screen.findByText(/Stores stays beneath Retail from Jan 1, 2026/),
    ).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Cancel Move' }))

    // Assert
    await waitFor(() =>
      expect(mockCancelMove).toHaveBeenCalledWith({
        id: 'stores',
        periodId: 'period-2',
      }),
    )
  })

  it.each([
    ['another organization', {}, false],
    [
      'the top of the tree, saying which have an owner set',
      { isRoot: true, parentPeriods: [], ancestors: [] },
      true,
    ],
  ])('lists the teams owned by %s', async (_, overrides, saysOwnerSet) => {
    // Arrange
    showOrganization(overrides)
    mockClaims.add('Permissions.Teams.View')
    mockSearchParams = new URLSearchParams('section=teams')
    mockTeams.mockReturnValue({
      currentData: [
        {
          id: 'tribe',
          key: 4,
          name: 'Platform Tribe',
          code: 'TRIBE',
          type: 'Team of Teams',
          isOwnerSet: true,
        },
      ],
      isFetching: false,
    })

    // Act
    await renderPage()

    // Assert
    expect(mockTeams).toHaveBeenCalledWith('stores')
    expect(
      screen.getByRole('link', { name: 'Platform Tribe' }),
    ).toHaveAttribute('href', '/organizations/team-of-teams/4')
    expect(screen.queryByText('Owner Set') !== null).toBe(saysOwnerSet)
  })

  it('offers a retry when the teams fail to load', async () => {
    // Arrange
    mockClaims.add('Permissions.Teams.View')
    mockSearchParams = new URLSearchParams('section=teams')
    mockTeams.mockReturnValue({
      error: refused({ status: 500 }),
      isFetching: false,
      refetch: vi.fn(),
    })

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })

  it('has no teams section for someone who cannot view teams', async () => {
    // Act
    await renderPage()

    // Assert
    expect(screen.queryByRole('tab', { name: 'Teams' })).toBeNull()
  })

  it('has no parent history for the top of the tree', async () => {
    // Arrange
    showOrganization({ isRoot: true, parentPeriods: [], ancestors: [] })

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('tab', { name: 'Activity' })).toBeInTheDocument()
    expect(screen.queryByRole('tab', { name: /Parent History/ })).toBeNull()
  })

  it('loads the activity only once its section is open', async () => {
    // Act
    await renderPage()

    // Assert
    expect(mockActivities).toHaveBeenLastCalledWith(expect.anything(), {
      skip: true,
    })
    expect(screen.queryByTestId('activity')).not.toBeInTheDocument()
  })

  it('shows the activity when the URL selects it', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('section=activities')

    // Act
    await renderPage()

    // Assert
    expect(screen.getByTestId('activity')).toBeInTheDocument()
    expect(mockActivities).toHaveBeenLastCalledWith(
      expect.objectContaining({ idOrKey: 'stores' }),
      { skip: false },
    )
  })

  it('offers a retry when the activity fails to load, not an empty timeline', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('section=activities')
    const refetch = vi.fn()
    mockActivities.mockReturnValueOnce({
      error: refused({ status: 500 }),
      isFetching: false,
      refetch,
    })

    // Act
    await renderPage()
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.queryByTestId('activity')).not.toBeInTheDocument()
    expect(refetch).toHaveBeenCalled()
  })

  it('offers a retry when the record fails to load', async () => {
    // Arrange
    mockQuery.mockReturnValue({
      error: refused({ status: 500 }),
      isFetching: false,
      refetch: vi.fn(),
    })

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(mockNotFound).not.toHaveBeenCalled()
  })

  it.each([
    ['the organization does not exist', true],
    ['the feature is off', false],
  ])('is not found when %s', async (_, flagOn) => {
    // Arrange
    mockFlagOn = flagOn
    if (flagOn)
      mockQuery.mockReturnValue({
        error: refused({ status: 404 }),
        isFetching: false,
      })
    vi.spyOn(console, 'error').mockImplementation(() => {})

    // Act / Assert
    await expect(renderPage()).rejects.toThrow('NEXT_NOT_FOUND')
    expect(mockQuery.mock.calls.length > 0).toBe(flagOn)
  })
})
