import React from 'react'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import dayjs from 'dayjs'
import type {
  AccessElevationsGetHistoryParams,
  RecordedElevationDto,
} from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import { asInstant } from '@/src/utils/instant'
import { ElevationPollingInterval } from '@/src/store/features/user-management/elevation-api'
import AdminAccessPage from './page'

const mockHasPermissionClaim = vi.fn()
// Which permissions the viewer holds.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// What the page's permission wrapper is asked for. Set while the module loads, so never cleared.
const mockGate = vi.hoisted(() => ({ asked: [] as unknown[] }))
// The page itself, not its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: React.ComponentType<any>, ...gate: unknown[]) => {
    mockGate.asked = gate
    return Component
  }) as unknown as typeof import('@/src/components/hoc').authorizePage,
}))

// The document title is not under test.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

const mockActive = vi.fn()
const mockHistory =
  vi.fn<(params: AccessElevationsGetHistoryParams, options: object) => object>()
const mockFilters = vi.fn()
// What the server answers, and what the history is asked for.
vi.mock(
  import('@/src/store/features/user-management/access-elevations-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetActiveElevationsQuery: (_: void, options: object) =>
        mockActive(options),
      useGetElevationHistoryQuery: (
        params: AccessElevationsGetHistoryParams,
        options: object,
      ) => mockHistory(params, options),
      useGetElevationHistoryFiltersQuery: (_: void, options: object) =>
        mockFilters(options),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/access-elevations-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/access-elevations-api')
    >),
  }),
)

const on: RecordedElevationDto = {
  id: 2,
  person: { id: 'u-1', name: 'Alex Adams' },
  areas: [{ code: 'Roadmaps', name: 'Roadmaps' }],
  reason: 'Fix an orphaned roadmap',
  startedAt: asInstant('2026-12-27T09:00:00Z'),
  endsAt: asInstant('2026-12-27T10:00:00Z'),
}

const past: RecordedElevationDto = {
  ...on,
  id: 1,
  person: { id: 'u-2', name: 'Sam Smith' },
  reason: 'Check a complaint',
  ending: 'RanOut',
}

const history = (items: RecordedElevationDto[], totalCount = items.length) => {
  const data = { items, totalCount, totalPages: Math.ceil(totalCount / 50) }
  return { data, currentData: data, isFetching: false, refetch: vi.fn() }
}

const failed = () => ({
  isFetching: false,
  isLoading: false,
  error: refused({ status: 500 }),
  refetch: vi.fn(),
})

const filterOptions = {
  people: [
    { id: 'u-1', name: 'Alex Adams' },
    { id: 'u-2', name: 'Sam Smith' },
  ],
  areas: [
    { code: 'Roadmaps', name: 'Roadmaps' },
    { code: 'TimeAway', name: 'Time Away' },
  ],
}

const lastAsked = () => mockHistory.mock.lastCall![0]

const choose = async (filter: string, option: string) => {
  await userEvent.click(screen.getByRole('combobox', { name: filter }))
  await userEvent.click(
    await screen.findByText(option, {
      selector: '.ant-select-item-option-content',
    }),
  )
}

describe('AdminAccessPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockActive.mockReturnValue({ data: [on], isLoading: false })
    mockHistory.mockReturnValue(history([past]))
    mockFilters.mockReturnValue({ data: filterOptions })
  })

  it('is only for those who may view admin access', () => {
    // Arrange / Act / Assert
    expect(mockGate.asked).toEqual([
      'Permission',
      'Permissions.AccessElevations.View',
    ])
  })

  it('keeps every list current while the page is in use', () => {
    // Arrange / Act
    render(<AdminAccessPage />)

    // Assert
    const live = {
      pollingInterval: ElevationPollingInterval,
      skipPollingIfUnfocused: true,
      refetchOnFocus: true,
      refetchOnMountOrArgChange: true,
    }
    expect(mockActive).toHaveBeenLastCalledWith(live)
    expect(mockFilters).toHaveBeenLastCalledWith(live)
    expect(mockHistory).toHaveBeenLastCalledWith(expect.anything(), live)
  })

  it('refreshes every list at once, so nobody whose access just ended is in both', async () => {
    // Arrange
    const refetchActive = vi.fn()
    const refetchFilters = vi.fn()
    const loaded = history([past])
    mockActive.mockReturnValue({ data: [on], refetch: refetchActive })
    mockFilters.mockReturnValue({
      data: filterOptions,
      refetch: refetchFilters,
    })
    mockHistory.mockReturnValue(loaded)
    render(<AdminAccessPage />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'reload' }))

    // Assert
    expect(refetchActive).toHaveBeenCalledTimes(1)
    expect(refetchFilters).toHaveBeenCalledTimes(1)
    expect(loaded.refetch).toHaveBeenCalledTimes(1)
  })

  it('shows what is on now apart from what has ended', async () => {
    // Arrange / Act
    render(<AdminAccessPage />)

    // Assert
    const [active, ended] = await screen.findAllByRole('grid')
    expect(
      await within(active).findByText('Fix an orphaned roadmap'),
    ).toBeInTheDocument()
    expect(within(active).queryByText('Check a complaint')).toBeNull()
    expect(
      await within(ended).findByText('Check a complaint'),
    ).toBeInTheDocument()
    expect(within(ended).getByText('Ran out')).toBeInTheDocument()
  })

  it.each([true, false])(
    'links names to user pages only for a viewer who can open them (%s)',
    async (canViewUsers) => {
      // Arrange
      mockHasPermissionClaim.mockImplementation(
        (claim: string) => claim !== 'Permissions.Users.View' || canViewUsers,
      )

      // Act
      render(<AdminAccessPage />)

      // Assert
      const grid = (await screen.findAllByRole('grid'))[0]
      const name = await within(grid).findByText('Alex Adams')
      expect(name.closest('a')?.getAttribute('href') ?? null).toBe(
        canViewUsers ? '/settings/user-management/users/u-1' : null,
      )
    },
  )

  it('asks the server for the person and area chosen, from the first page', async () => {
    // Arrange
    mockHistory.mockReturnValue(history([past], 120))
    render(<AdminAccessPage />)
    await userEvent.click(
      document.querySelector('.ant-pagination-next button')!,
    )
    expect(lastAsked().page).toBe(2)

    // Act
    await choose('Person', 'Sam Smith')
    await choose('Area', 'Time Away')

    // Assert
    expect(lastAsked()).toMatchObject({
      userId: 'u-2',
      area: 'TimeAway',
      page: 1,
    })
  })

  it("asks for whole days, the last one included, in the viewer's calendar", async () => {
    // Arrange
    render(<AdminAccessPage />)
    expect(lastAsked()).toMatchObject({ from: undefined, to: undefined })

    // Act
    await userEvent.click(screen.getByPlaceholderText('Started from'))
    await userEvent.click(await screen.findByText('Last 7 days'))

    // Assert
    const today = dayjs().startOf('day')
    expect(lastAsked()).toMatchObject({
      from: today.subtract(6, 'day').toISOString(),
      to: today.add(1, 'day').toISOString(),
    })
  })

  it('says a list failed to load rather than that nobody had access', async () => {
    // Arrange
    mockActive.mockReturnValue(failed())
    mockHistory.mockReturnValue(failed())

    // Act
    render(<AdminAccessPage />)

    // Assert
    expect(
      screen.getByText('Failed to load who has admin access on.'),
    ).toBeInTheDocument()
    expect(screen.getByText('Failed to load the history.')).toBeInTheDocument()
    expect(screen.queryByRole('grid')).toBeNull()
  })

  it('keeps what is shown when a refresh fails, and says it may be out of date', async () => {
    // Arrange
    mockActive.mockReturnValue({ ...failed(), data: [on] })
    const loaded = history([past])
    mockHistory.mockReturnValue({ ...loaded, ...failed() })

    // Act
    render(<AdminAccessPage />)

    // Assert
    expect(
      screen.getByText(/^Who has admin access on could not be refreshed/),
    ).toBeInTheDocument()
    expect(
      screen.getByText(/^The history could not be refreshed/),
    ).toBeInTheDocument()
    expect(
      await screen.findByText('Fix an orphaned roadmap'),
    ).toBeInTheDocument()
    expect(await screen.findByText('Check a complaint')).toBeInTheDocument()
  })

  it("does not show the last filter's rows while the next one loads", async () => {
    // Arrange
    mockHistory.mockReturnValue({
      ...history([past]),
      currentData: undefined,
      isFetching: true,
    })

    // Act
    render(<AdminAccessPage />)

    // Assert
    expect(
      await screen.findByText('Fix an orphaned roadmap'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Check a complaint')).toBeNull()
    expect(screen.queryByText('No admin access has ended yet.')).toBeNull()
  })

  it('says when nothing matches, and asks for everything again once a filter is cleared', async () => {
    // Arrange
    mockHistory.mockReturnValue(history([]))
    render(<AdminAccessPage />)
    expect(
      screen.getAllByText('No admin access has ended yet.')[0],
    ).toBeInTheDocument()
    await choose('Area', 'Time Away')
    expect(
      screen.getAllByText('No past admin access matches the filters.')[0],
    ).toBeInTheDocument()

    // Act
    await userEvent.click(document.querySelector('.ant-select-clear')!)

    // Assert
    expect(lastAsked().area).toBeUndefined()
  })

  it('says when the choices to filter by failed to load', () => {
    // Arrange
    mockFilters.mockReturnValue(failed())

    // Act
    render(<AdminAccessPage />)

    // Assert
    expect(
      screen.getByText('Failed to load the people and areas to filter by.'),
    ).toBeInTheDocument()
  })

  it('leaves each date box its own name', () => {
    // Arrange / Act
    render(<AdminAccessPage />)

    // Assert — antd puts one label on both boxes, which hides the placeholders naming them
    for (const placeholder of ['Started from', 'Started to'])
      expect(screen.getByPlaceholderText(placeholder)).not.toHaveAttribute(
        'aria-label',
      )
  })

  it('offers no sorting or export of the history, which would cover only the page shown', async () => {
    // Arrange
    render(<AdminAccessPage />)
    const ended = (await screen.findAllByRole('grid'))[1]

    // Act
    await userEvent.click(within(ended).getByText('Started'))

    // Assert
    expect(ended.querySelector('[aria-sort="ascending"]')).toBeNull()
    expect(screen.queryByRole('button', { name: /export/i })).toBeNull()
  })
})
