import React from 'react'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { FilterOptionsSource } from '@/src/components/common/wayd-grid'
import {
  ElevationArea,
  type RecordedElevationDto,
} from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import { asInstant } from '@/src/utils/instant'
import { ElevationPollingInterval } from '@/src/store/features/user-management/elevation-api'
import { AREA_NAMES } from './_components/recorded-elevation'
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
const mockPeople = vi.fn<FilterOptionsSource['load']>()
// Who has access on, and the people the history can be narrowed to.
vi.mock(
  import('@/src/store/features/user-management/access-elevations-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetActiveElevationsQuery: (_: void, options: object) =>
        mockActive(options),
      useElevationHistoryFilterOptions: () => () => ({ load: mockPeople }),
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

const mockHistory = vi.hoisted(() => vi.fn())
// What the server answers for each page of the history the grid asks for.
vi.mock(
  import('@/src/services/api/access-elevations'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    accessElevationsGetHistory: mockHistory,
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

const failed = () => ({
  isFetching: false,
  isLoading: false,
  error: refused({ status: 500 }),
  refetch: vi.fn(),
})

const lastAsked = () => mockHistory.mock.lastCall![0]

const chooseArea = async (option: string) => {
  await userEvent.click(screen.getByRole('combobox', { name: 'Area' }))
  await userEvent.click(
    await screen.findByText(option, {
      selector: '.ant-select-item-option-content',
    }),
  )
}

/** The filter button under a column of the history. */
const filterToggleOf = (header: string) => {
  const th = screen.getAllByText(header).at(-1)!.closest('th')!
  const index = Array.from(th.parentElement!.children).indexOf(th)
  const below = th.parentElement!.nextElementSibling!.children[index]
  return within(below as HTMLElement).queryByRole('button', {
    name: /Filter column/,
  })
}

describe('AdminAccessPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockActive.mockReturnValue({ data: [on], isLoading: false })
    mockHistory.mockReset()
    mockHistory.mockResolvedValue({ items: [past], totalCount: 1 })
    mockPeople.mockResolvedValue({
      options: [
        { value: 'u-1', label: 'Alex Adams' },
        { value: 'u-2', label: 'Sam Smith' },
      ],
      hasMore: false,
    })
  })

  it('is only for those who may view admin access', () => {
    // Arrange / Act / Assert
    expect(mockGate.asked).toEqual([
      'Permission',
      'Permissions.AccessElevations.View',
    ])
  })

  it('keeps who has access on current while the page is in use', () => {
    // Arrange / Act
    render(<AdminAccessPage />)

    // Assert
    expect(mockActive).toHaveBeenLastCalledWith({
      pollingInterval: ElevationPollingInterval,
      skipPollingIfUnfocused: true,
      refetchOnFocus: true,
      refetchOnMountOrArgChange: true,
    })
  })

  it('reads the history again whenever who has access on is, even if that fails', async () => {
    // Arrange
    mockActive.mockReturnValue({ data: [on], startedTimeStamp: 1 })
    const { rerender } = render(<AdminAccessPage />)
    await screen.findByText('Check a complaint')
    mockHistory.mockClear()

    // Act
    mockActive.mockReturnValue({ ...failed(), data: [on], startedTimeStamp: 2 })
    rerender(<AdminAccessPage />)

    // Assert
    await waitFor(() => expect(mockHistory).toHaveBeenCalledTimes(1))
  })

  it('refreshes both lists at once, so nobody whose access just ended is in both', async () => {
    // Arrange
    const refetchActive = vi.fn()
    mockActive.mockReturnValue({ data: [on], refetch: refetchActive })
    render(<AdminAccessPage />)
    await screen.findByText('Check a complaint')
    mockHistory.mockClear()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'reload' }))

    // Assert
    expect(refetchActive).toHaveBeenCalledTimes(1)
    expect(mockHistory).toHaveBeenCalledTimes(1)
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

  it('asks the server for the area chosen, and for any again once it is cleared', async () => {
    // Arrange
    render(<AdminAccessPage />)
    await screen.findByText('Check a complaint')
    expect(lastAsked().area).toBeUndefined()

    // Act
    await chooseArea('Time Away')
    await waitFor(() => expect(lastAsked().area).toBe('TimeAway'))
    await userEvent.click(document.querySelector('.ant-select-clear')!)

    // Assert
    await waitFor(() => expect(lastAsked().area).toBeUndefined())
  })

  it('offers every area', () => {
    // Arrange / Act / Assert
    expect(Object.keys(AREA_NAMES).sort()).toEqual(
      Object.values(ElevationArea).sort(),
    )
  })

  it('asks the server for the person chosen in the column, by id', async () => {
    // Arrange
    render(<AdminAccessPage />)
    await screen.findByText('Check a complaint')

    // Act
    await userEvent.click(filterToggleOf('Person')!)
    const option = (await screen.findAllByText('Sam Smith')).find((e) =>
      e.closest('label'),
    )!
    await userEvent.click(
      within(option.closest('label')!).getByRole('checkbox'),
    )

    // Assert
    await waitFor(() =>
      expect(lastAsked()).toMatchObject({ filter: 'person=u\\-2', page: 1 }),
    )
  })

  it.each([
    ['Person', 'person asc'],
    ['Started', 'startedAt asc'],
  ])('sorts by %s on the server', async (header, sort) => {
    // Arrange
    render(<AdminAccessPage />)
    await screen.findByText('Check a complaint')

    // Act
    await userEvent.click(screen.getAllByText(header).at(-1)!)

    // Assert
    await waitFor(() => expect(lastAsked()).toMatchObject({ sort }))
  })

  it.each(['Areas', 'Reason', 'Ended', 'How It Ended'])(
    'offers no filter or sort of %s, which the server works out after reading the page',
    async (header) => {
      // Arrange / Act
      render(<AdminAccessPage />)
      await screen.findByText('Check a complaint')

      // Assert
      expect(filterToggleOf('Started')).not.toBeNull()
      expect(filterToggleOf(header)).toBeNull()
      const asked = mockHistory.mock.calls.length
      await userEvent.click(screen.getAllByText(header).at(-1)!)
      expect(mockHistory).toHaveBeenCalledTimes(asked)
    },
  )

  it('says a list failed to load rather than that nobody had access', async () => {
    // Arrange
    mockActive.mockReturnValue(failed())
    mockHistory.mockRejectedValue(refused({ status: 500 }))

    // Act
    render(<AdminAccessPage />)
    await waitFor(() => expect(mockHistory).toHaveBeenCalled())

    // Assert
    expect(
      screen.getByText('Failed to load who has admin access on.'),
    ).toBeInTheDocument()
    expect(await screen.findAllByText(/could not be loaded/i)).not.toHaveLength(
      0,
    )
    expect(screen.queryByText('No admin access has ended yet.')).toBeNull()
    expect(screen.queryByText(/out of date/)).toBeNull()
  })

  it('keeps what is shown when a refresh fails, and says it may be out of date until one works', async () => {
    // Arrange
    const show = (startedTimeStamp: number) =>
      mockActive.mockReturnValue({ ...failed(), data: [on], startedTimeStamp })
    show(1)
    const { rerender } = render(<AdminAccessPage />)
    await screen.findByText('Check a complaint')

    // Act
    mockHistory.mockRejectedValueOnce(refused({ status: 500 }))
    show(2)
    rerender(<AdminAccessPage />)

    // Assert
    expect(
      await screen.findByText(/^Some rows could not be loaded/),
    ).toBeInTheDocument()
    expect(
      screen.getByText(/^Who has admin access on could not be refreshed/),
    ).toBeInTheDocument()
    expect(screen.getByText('Fix an orphaned roadmap')).toBeInTheDocument()
    expect(screen.getByText('Check a complaint')).toBeInTheDocument()
    show(3)
    rerender(<AdminAccessPage />)
    await waitFor(() =>
      expect(screen.queryByText(/^Some rows could not be loaded/)).toBeNull(),
    )
  })

  it('tells an empty history from one where nothing matches', async () => {
    // Arrange
    mockHistory.mockResolvedValue({ items: [], totalCount: 0 })
    render(<AdminAccessPage />)
    expect(
      (await screen.findAllByText('No admin access has ended yet.'))[0],
    ).toBeInTheDocument()

    // Act
    await chooseArea('Time Away')

    // Assert
    expect(
      (
        await screen.findAllByText('No past admin access matches the filters.')
      )[0],
    ).toBeInTheDocument()
  })
})
