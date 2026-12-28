import {
  useGetSprintBacklogQuery,
  useGetSprintQuery,
  useGetSprintScopeQuery,
  useGetSprintScopeSummaryQuery,
} from '@/src/store/features/work-management/sprints-api'
import { IterationState } from '@/src/components/types'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ReactNode, Suspense } from 'react'
import { Mock, vi } from 'vitest'
import type { SprintScopeGridProps } from '../_components/sprint-scope-grid'
import SprintDetailsPage from './page'

vi.mock('@/src/store/features/work-management/sprints-api', () => ({
  useGetSprintActivitiesQuery: vi.fn(() => ({})),
  useGetSprintBacklogQuery: vi.fn(),
  useGetSprintMetricsQuery: vi.fn(() => ({})),
  useGetSprintQuery: vi.fn(),
  useGetSprintScopeQuery: vi.fn(),
  useGetSprintScopeSummaryQuery: vi.fn(),
  useLazyGetSprintActivitiesQuery: vi.fn(() => [vi.fn()]),
}))
vi.mock('@/src/store/features/organizations/team-api', () => ({
  useGetTeamSprintsQuery: () => ({ data: undefined }),
}))
vi.mock('@/src/components/hoc', () => ({
  authorizePage: (component: unknown) => component,
}))
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: () => false }),
}))
vi.mock('@/src/hooks', () => ({
  useDocumentTitle: vi.fn(),
  useFeatureFlag: () => ({ isEnabled: false }),
}))
vi.mock('@/src/components/common', async () => ({
  ...(await vi.importActual<object>(
    '@/src/components/common/load-failed-alert',
  )),
  LoadFailedAlert: (
    await vi.importActual<{ default: unknown }>(
      '@/src/components/common/load-failed-alert',
    )
  ).default,
  IconMenu: () => null,
  PageActions: () => null,
  WaydTooltip: ({ children }: { children: ReactNode }) => <>{children}</>,
}))
vi.mock('@/src/components/common/activities', () => ({
  ACTIVITY_LOG_PAGE_SIZE: 50,
  ActivityLogExportButton: () => null,
  ActivityLogTimeline: () => null,
  useActivityLog: () => ({ timelineProps: {} }),
}))
vi.mock('@/src/components/common/planning', () => ({
  IterationStateTag: () => null,
  sprintTypeLabels: {},
}))
vi.mock('@/src/components/common/external-icon-link', () => ({
  default: () => null,
}))
vi.mock('@/src/components/common/record', () => ({
  RecordLayout: ({ children }: { children: (s: string) => ReactNode }) => (
    <>{children('backlog')}</>
  ),
}))
vi.mock('@/src/app/work/sprints/_components', () => ({
  ChangeSprintLifecycleForm: () => null,
  CorrectSprintActualDatesForm: () => null,
  SprintBacklogGrid: () => <div>current items</div>,
  SprintDetails: () => null,
  SprintLifecycleAction: {},
  SprintScopeGrid: ({ scope, isLoading, refetch }: SprintScopeGridProps) => (
    <div>
      <div>scope items: {isLoading ? 'loading' : scope?.items.length}</div>
      <button onClick={refetch}>Refresh scope</button>
    </div>
  ),
  SprintTeamDaysOffForm: () => null,
  SprintTypeForm: () => null,
}))
vi.mock('./_components/sprint-facts', () => ({ default: () => null }))
vi.mock('./_components/sprint-sections', () => ({
  SprintSections: {
    Overview: 'overview',
    Backlog: 'backlog',
    Capacity: 'capacity',
    Activities: 'activities',
  },
  sprintSections: () => [],
}))
vi.mock('../_components/sprint-capacity-section', () => ({
  default: () => null,
}))
vi.mock('next/navigation', () => ({
  notFound: vi.fn(),
  useRouter: () => ({ push: vi.fn() }),
  useSearchParams: () => new URLSearchParams('section=backlog'),
}))

const renderPage = async () => {
  const params = Promise.resolve({ key: '101' })
  // A new element each time, so a rerender reads the mocked queries again.
  const page = () => (
    <Suspense>
      <SprintDetailsPage params={params} />
    </Suspense>
  )
  let view!: ReturnType<typeof render>
  await act(async () => {
    view = render(page())
  })
  return { rerender: () => act(async () => view.rerender(page())) }
}

const mockScope = (query: object) =>
  (useGetSprintScopeQuery as Mock).mockReturnValue({
    isFetching: false,
    refetch: vi.fn(),
    ...query,
  })

const mockSummary = (summary: object | undefined) =>
  (useGetSprintScopeSummaryQuery as Mock).mockReturnValue({ data: summary })

describe('SprintDetailsPage backlog', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    ;(useGetSprintQuery as Mock).mockReturnValue({
      data: {
        id: 'sprint-1',
        key: 101,
        name: 'Sprint 1',
        state: { id: IterationState.Active, name: 'Active' },
        team: { id: 'team-1', key: 1, name: 'Team 1' },
      },
      isLoading: false,
    })
    ;(useGetSprintBacklogQuery as Mock).mockReturnValue({ data: [] })
    mockScope({ currentData: { items: [{}, {}] } })
    mockSummary({
      historyIncomplete: false,
      effectiveStart: '2025-01-02T00:00:00Z',
    })
  })

  it('does not read the scope items while the current backlog shows', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    expect(screen.getByText('current items')).toBeInTheDocument()
    expect(useGetSprintScopeSummaryQuery).toHaveBeenLastCalledWith(101, {
      skip: false,
    })
    expect(useGetSprintScopeQuery).toHaveBeenLastCalledWith(101, { skip: true })
  })

  it('reads the scope items once Sprint Scope is chosen', async () => {
    // Arrange
    await renderPage()

    // Act
    await userEvent.click(screen.getByText('Sprint Scope'))

    // Assert
    expect(screen.getByText('scope items: 2')).toBeInTheDocument()
    expect(useGetSprintScopeQuery).toHaveBeenLastCalledWith(101, {
      skip: false,
    })
  })

  it('refreshes the scope items from the grid', async () => {
    // Arrange
    const refetch = vi.fn()
    mockScope({ currentData: { items: [] }, refetch })
    await renderPage()
    await userEvent.click(screen.getByText('Sprint Scope'))

    // Act
    await userEvent.click(screen.getByText('Refresh scope'))

    // Assert
    expect(refetch).toHaveBeenCalledTimes(1)
  })

  it('shows loading, not the items read before, while the scope is read again', async () => {
    // Arrange: what the hook returns once a change removed the skipped result
    mockScope({
      data: { items: [{}, {}] },
      currentData: undefined,
      isLoading: false,
      isFetching: true,
    })
    await renderPage()

    // Act
    await userEvent.click(screen.getByText('Sprint Scope'))

    // Assert
    expect(screen.getByText('scope items: loading')).toBeInTheDocument()
  })

  it('says the scope failed to load rather than showing no items', async () => {
    // Arrange
    const refetch = vi.fn()
    mockScope({ currentData: undefined, error: new Error('down'), refetch })
    await renderPage()
    await userEvent.click(screen.getByText('Sprint Scope'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: /Retry/ }))

    // Assert
    expect(
      screen.getByText('Failed to load the sprint scope.'),
    ).toBeInTheDocument()
    expect(screen.queryByText(/scope items/)).not.toBeInTheDocument()
    expect(refetch).toHaveBeenCalledTimes(1)
  })

  it('keeps the items shown when a refresh of them fails', async () => {
    // Arrange
    mockScope({ currentData: { items: [{}, {}] }, error: new Error('down') })
    await renderPage()

    // Act
    await userEvent.click(screen.getByText('Sprint Scope'))

    // Assert
    expect(screen.getByText('scope items: 2')).toBeInTheDocument()
  })

  it('leaves the scope view with a warning when the history turns out incomplete', async () => {
    // Arrange
    const { rerender } = await renderPage()
    await userEvent.click(screen.getByText('Sprint Scope'))
    mockSummary({
      historyIncomplete: true,
      effectiveStart: '2025-01-02T00:00:00Z',
    })

    // Act
    await rerender()

    // Assert
    expect(screen.getByText(/History incomplete/)).toBeInTheDocument()
    expect(screen.queryByText('Sprint Scope')).not.toBeInTheDocument()
    expect(screen.getByText('current items')).toBeInTheDocument()
    expect(useGetSprintScopeQuery).toHaveBeenLastCalledWith(101, { skip: true })
  })
})
