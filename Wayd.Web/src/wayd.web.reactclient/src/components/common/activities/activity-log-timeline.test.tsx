import { act, render, screen, fireEvent, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { App } from 'antd'
import {
  ActivityCategory,
  ActivityLogDto,
  EventActorKind,
} from '@/src/services/api/wayd.schemas'
import ActivityLogTimeline, {
  clientHost,
  isActivityMatchingQuery,
} from './activity-log-timeline'
import { asInstant } from '@/src/utils/instant'

vi.mock('./export-activities-modal', () => {
  const MockExportModal = ({ open }: any) =>
    open ? <div>Export Activity History</div> : null
  MockExportModal.displayName = 'MockExportModal'
  return { default: MockExportModal }
})

vi.mock(import('./compare-payload-modal'), async (importOriginal) => {
  const MockCompareModal = ({ open }: any) =>
    open ? <div>Compare Event Payloads</div> : null
  MockCompareModal.displayName = 'MockCompareModal'
  return {
    default: MockCompareModal,
    isComparableActivity: (await importOriginal()).isComparableActivity,
  }
})

const createActivity = (
  overrides: Partial<ActivityLogDto> = {},
): ActivityLogDto => ({
  id: 1,
  eventType: 'TeamCreatedEvent',
  category: ActivityCategory.Created,
  domainArea: 'Organization',
  aggregateType: 'Team',
  aggregateId: '22222222-2222-2222-2222-222222222222',
  actorKind: EventActorKind.User,
  timestamp: asInstant('2026-04-01T09:00:00Z'),
  eventVersion: '1.0',
  payload: JSON.stringify({
    name: 'Alpha Team',
    code: 'ALPHA',
    type: 'Team',
  }),
  summary: 'Team Created',
  isRelated: false,
  ...overrides,
})

describe('ActivityLogTimeline', () => {
  it('renders a skeleton while loading', () => {
    const { container } = render(
      <ActivityLogTimeline activities={undefined} isLoading={true} />,
    )

    expect(container.querySelector('.ant-skeleton')).toBeInTheDocument()
  })

  it('renders the empty description when there is no activity history', () => {
    render(
      <ActivityLogTimeline
        activities={[]}
        isLoading={false}
        emptyDescription="No activities recorded."
      />,
    )

    expect(screen.getByText('No activities recorded.')).toBeInTheDocument()
  })

  it('renders activity items in the ledger list with summary and actor kind', () => {
    const activities = [
      createActivity({
        id: 2,
        summary: 'Team Created',
        actorKind: EventActorKind.User,
      }),
      createActivity({
        id: 3,
        eventType: 'TeamDeactivatedEvent',
        summary: 'Team Deactivated',
        actorKind: EventActorKind.System,
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(screen.getAllByText('Team Created').length).toBeGreaterThanOrEqual(1)
    expect(screen.getByText('Team Deactivated')).toBeInTheDocument()
    expect(screen.getAllByText('User').length).toBeGreaterThanOrEqual(1)
    expect(screen.getByText('System')).toBeInTheDocument()
  })

  it.each([
    [ActivityCategory.Created, 'Created'],
    [ActivityCategory.Updated, 'Updated'],
    [ActivityCategory.ScheduleChanged, 'Schedule Change'],
    [ActivityCategory.StatusChanged, 'Status Change'],
    [ActivityCategory.StateChanged, 'State Change'],
    [ActivityCategory.Access, 'Access'],
    [ActivityCategory.Health, 'Health'],
    [ActivityCategory.Removed, 'Removed'],
    [ActivityCategory.Baseline, 'Baseline'],
  ])('badges the %s category as %s', (category, expectedBadge) => {
    render(
      <ActivityLogTimeline
        activities={[createActivity({ id: 2, category })]}
        isLoading={false}
      />,
    )

    expect(screen.getAllByText(expectedBadge).length).toBeGreaterThanOrEqual(1)
  })

  it('badges from the category, not from words in the event type', () => {
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 2,
            eventType: 'ProjectCreatedEvent',
            summary: 'Project Opened',
            category: ActivityCategory.StatusChanged,
          }),
        ]}
        isLoading={false}
      />,
    )

    expect(screen.getAllByText('Status Change').length).toBeGreaterThanOrEqual(
      1,
    )
    expect(screen.queryByText('Created')).not.toBeInTheDocument()
  })

  it('explains a baseline as the start of tracking when it is selected', () => {
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 2,
            eventType: 'ProjectBaselinedEvent',
            summary: 'Project Baselined',
            category: ActivityCategory.Baseline,
            actorKind: EventActorKind.System,
          }),
        ]}
        isLoading={false}
      />,
    )

    expect(screen.getByText('Tracking started')).toBeInTheDocument()
    expect(
      screen.queryByText(
        'Tracking started. Earlier entries may be incomplete.',
      ),
    ).not.toBeInTheDocument()
  })

  it('marks where tracking started when entries precede the baseline', () => {
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 4,
            eventType: 'ProjectDetailsUpdatedEvent',
            summary: 'Project Details Updated',
            category: ActivityCategory.Updated,
            timestamp: asInstant('2026-09-14T09:00:00Z'),
          }),
          createActivity({
            id: 3,
            eventType: 'ProjectBaselinedEvent',
            summary: 'Project Baselined',
            category: ActivityCategory.Baseline,
            timestamp: asInstant('2026-09-13T09:00:00Z'),
          }),
          createActivity({
            id: 2,
            eventType: 'ProjectStatusChangedEvent',
            summary: 'Project Status Changed',
            category: ActivityCategory.StatusChanged,
            timestamp: asInstant('2025-01-10T09:00:00Z'),
          }),
        ]}
        isLoading={false}
      />,
    )

    expect(
      screen.getByText('Tracking started. Earlier entries may be incomplete.'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Tracking started')).not.toBeInTheDocument()
  })

  it('marks where tracking started when older entries are not loaded yet', () => {
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 3,
            eventType: 'ProjectDetailsUpdatedEvent',
            summary: 'Project Details Updated',
            category: ActivityCategory.Updated,
          }),
          createActivity({
            id: 2,
            eventType: 'ProjectBaselinedEvent',
            summary: 'Project Baselined',
            category: ActivityCategory.Baseline,
          }),
        ]}
        isLoading={false}
        totalCount={3}
        hasMore={true}
        onLoadMore={vi.fn()}
      />,
    )

    expect(
      screen.getByText('Tracking started. Earlier entries may be incomplete.'),
    ).toBeInTheDocument()
  })

  it('does not mark tracking started above another record’s history', () => {
    const version = {
      aggregateType: 'ScoringModel',
      aggregateId: '33333333-3333-3333-3333-333333333333',
    }
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 3,
            eventType: 'ScoringModelFamilyBaselinedEvent',
            summary: 'Scoring Model Family Baselined',
            category: ActivityCategory.Baseline,
            aggregateType: 'ScoringModelFamily',
            aggregateId: '44444444-4444-4444-4444-444444444444',
            timestamp: asInstant('2026-12-18T09:00:00Z'),
          }),
          createActivity({
            id: 2,
            ...version,
            eventType: 'ScoringModelActivatedEvent',
            summary: 'Scoring Model Activated',
            category: ActivityCategory.StatusChanged,
            timestamp: asInstant('2026-06-02T09:00:00Z'),
          }),
          createActivity({
            id: 1,
            ...version,
            eventType: 'ScoringModelCreatedEvent',
            summary: 'Scoring Model Created',
            category: ActivityCategory.Created,
            timestamp: asInstant('2026-06-01T09:00:00Z'),
          }),
        ]}
        isLoading={false}
        totalCount={3}
        hasMore={true}
        onLoadMore={vi.fn()}
      />,
    )

    expect(
      screen.queryByText(
        'Tracking started. Earlier entries may be incomplete.',
      ),
    ).not.toBeInTheDocument()
  })

  it('selects the first activity by default and displays its properties in the inspector pane', () => {
    const activities = [
      createActivity({
        id: 2,
        payload: JSON.stringify({
          name: 'Phoenix Team',
          code: 'PHX',
        }),
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(screen.getByText('Phoenix Team')).toBeInTheDocument()
    expect(screen.getByText('PHX')).toBeInTheDocument()
    expect(screen.getByText('Event Properties')).toBeInTheDocument()
    expect(screen.queryByText(/UTC/)).not.toBeInTheDocument()
  })

  it('renders null or empty event properties as None', () => {
    const activities = [
      createActivity({
        id: 2,
        payload: JSON.stringify({
          name: 'Phoenix Team',
          description: null,
        }),
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(screen.getByText('Description')).toBeInTheDocument()
    expect(screen.getByText('None')).toBeInTheDocument()
  })

  it('switches selected activity when clicking an item in the ledger list', async () => {
    const user = userEvent.setup()
    const activities = [
      createActivity({
        id: 2,
        summary: 'Team Created',
        payload: JSON.stringify({ name: 'Phoenix Team', code: 'PHX' }),
      }),
      createActivity({
        id: 3,
        eventType: 'TeamUpdatedEvent',
        summary: 'Team Updated',
        payload: JSON.stringify({ name: 'Orion Team', code: 'ORN' }),
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    // Initially act-1 is selected
    expect(screen.getByText('Phoenix Team')).toBeInTheDocument()

    await user.click(screen.getByText('Team Updated'))

    // Now act-2 details are displayed
    expect(screen.getByText('Orion Team')).toBeInTheDocument()
    expect(screen.getByText('ORN')).toBeInTheDocument()
  })

  it('renders employee actor card with link when employee details are provided', () => {
    const activities = [
      createActivity({
        id: 2,
        employee: {
          id: 'emp-uuid-1',
          key: 42,
          name: 'Sarah Connor',
        },
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(screen.getAllByText('Sarah Connor').length).toBeGreaterThanOrEqual(1)
    const link = screen.getByRole('link', { name: 'Sarah Connor' })
    expect(link).toBeInTheDocument()
    expect(link).toHaveAttribute('href', '/organizations/employees/42')
    expect(screen.getByText('Initiated by employee #42')).toBeInTheDocument()
  })

  it('renders direct action attribution when actor is user without linked employee', () => {
    const activities = [
      createActivity({
        id: 2,
        actorKind: EventActorKind.User,
        employee: undefined,
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(
      screen.getByText('Direct action performed by user'),
    ).toBeInTheDocument()
  })

  it('renders system process attribution when actor is system', () => {
    const activities = [
      createActivity({
        id: 2,
        actorKind: EventActorKind.System,
        employee: undefined,
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(
      screen.getByText('Automated action performed by platform'),
    ).toBeInTheDocument()
  })

  it('attributes an automation to who started it without presenting them as its author', () => {
    const activities = [
      createActivity({
        id: 2,
        actorKind: EventActorKind.Automation,
        employee: {
          id: 'emp-uuid-1',
          key: 42,
          name: 'Sarah Connor',
        },
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(screen.getAllByText('Automation').length).toBeGreaterThanOrEqual(1)
    expect(screen.getByText('started by Sarah Connor')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Sarah Connor' })).toHaveAttribute(
      'href',
      '/organizations/employees/42',
    )
    expect(
      screen.queryByText('Initiated by employee #42'),
    ).not.toBeInTheDocument()
  })

  it('describes an automation nobody started', () => {
    const activities = [
      createActivity({
        id: 2,
        actorKind: EventActorKind.Automation,
        employee: undefined,
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(
      screen.getByText('Automatic reaction to another change'),
    ).toBeInTheDocument()
  })

  it('filters activity items when typing in search input', async () => {
    const user = userEvent.setup()
    const activities = [
      createActivity({
        id: 2,
        summary: 'Deploy Production',
      }),
      createActivity({
        id: 3,
        eventType: 'RollbackEvent',
        summary: 'Rollback Release',
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    expect(
      screen.getAllByText('Deploy Production').length,
    ).toBeGreaterThanOrEqual(1)
    expect(screen.getByText('Rollback Release')).toBeInTheDocument()

    const searchInput = screen.getByPlaceholderText(
      'Search events, actors, or types...',
    )
    await user.type(searchInput, 'Deploy')

    expect(
      screen.getAllByText('Deploy Production').length,
    ).toBeGreaterThanOrEqual(1)
    expect(screen.queryByText('Rollback Release')).not.toBeInTheDocument()
  })

  it('matches a search against the badge an entry shows', async () => {
    const user = userEvent.setup()
    const activities = [
      createActivity({
        id: 2,
        eventType: 'IterationDateRangeChangedEvent',
        summary: 'Iteration Date Range Changed',
        category: ActivityCategory.ScheduleChanged,
      }),
      createActivity({
        id: 3,
        summary: 'Team Created',
      }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    await user.type(
      screen.getByPlaceholderText('Search events, actors, or types...'),
      'schedule change',
    )

    expect(
      screen.getAllByText('Iteration Date Range Changed').length,
    ).toBeGreaterThanOrEqual(1)
    expect(screen.queryByText('Team Created')).not.toBeInTheDocument()
  })

  it('renders load more toolbar with remaining count and triggers callback on click', async () => {
    const user = userEvent.setup()
    const handleLoadMore = vi.fn()
    const activities = [createActivity({ id: 2 })]

    render(
      <ActivityLogTimeline
        activities={activities}
        isLoading={false}
        totalCount={60}
        hasMore={true}
        onLoadMore={handleLoadMore}
      />,
    )

    expect(screen.getByText('Showing 1 of 60 events')).toBeInTheDocument()
    const loadMoreBtn = screen.getByRole('button', {
      name: /Load more activities \(59 remaining\)/i,
    })
    expect(loadMoreBtn).toBeInTheDocument()
    await user.click(loadMoreBtn)

    expect(handleLoadMore).toHaveBeenCalledTimes(1)
  })

  it('displays all loaded message when total count is reached', () => {
    const activities = Array.from({ length: 25 }, (_, i) =>
      createActivity({ id: i + 1 }),
    )

    render(
      <ActivityLogTimeline
        activities={activities}
        isLoading={false}
        totalCount={25}
        hasMore={false}
      />,
    )

    expect(screen.getByText('25 events')).toBeInTheDocument()
    expect(screen.getByText('All 25 activities loaded')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Load more activities/i }),
    ).not.toBeInTheDocument()
  })

  it('copies raw payload to clipboard and triggers context-aware message on click', async () => {
    const user = userEvent.setup()
    const writeTextMock = vi
      .spyOn(navigator.clipboard, 'writeText')
      .mockResolvedValue(undefined)

    const activities = [
      createActivity({
        id: 2,
        payload: JSON.stringify({ name: 'Alpha Team' }),
      }),
    ]

    render(
      <App>
        <ActivityLogTimeline activities={activities} isLoading={false} />
      </App>,
    )

    const collapseHeader = screen.getByText('Raw Event Payload & Traceability')
    await user.click(collapseHeader)

    const copyBtn = screen.getByRole('button', { name: /copy json/i })
    expect(copyBtn).toBeInTheDocument()
    fireEvent.click(copyBtn)

    expect(writeTextMock).toHaveBeenCalledWith(
      JSON.stringify({ name: 'Alpha Team' }, null, 2),
    )
  })

  describe.each([
    { indicator: 'correlation ID', buttonIndex: 0 },
    { indicator: 'payload', buttonIndex: 1 },
  ])('the copied indicator of the $indicator', ({ buttonIndex }) => {
    const renderCopyButton = () => {
      vi.spyOn(navigator.clipboard, 'writeText').mockResolvedValue(undefined)
      const { unmount } = render(
        <App>
          <ActivityLogTimeline
            activities={[createActivity({ correlationId: 'correlation-1' })]}
            isLoading={false}
          />
        </App>,
      )
      fireEvent.click(screen.getByText('Raw Event Payload & Traceability'))
      const button = screen.getAllByRole('button', { name: /^copy/i })[
        buttonIndex
      ]
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      return { button, unmount }
    }

    it('resets 2 seconds after the copy', () => {
      // Arrange
      const { button } = renderCopyButton()

      // Act
      fireEvent.click(button)

      // Assert
      act(() => vi.advanceTimersByTime(1999))
      expect(within(button).getByLabelText('check')).toBeInTheDocument()
      act(() => vi.advanceTimersByTime(1))
      expect(within(button).getByLabelText('copy')).toBeInTheDocument()
    })

    it('restarts its 2 seconds when copied again', () => {
      // Arrange
      const { button } = renderCopyButton()
      fireEvent.click(button)
      act(() => vi.advanceTimersByTime(1500))

      // Act
      fireEvent.click(button)

      // Assert
      act(() => vi.advanceTimersByTime(1999))
      expect(within(button).getByLabelText('check')).toBeInTheDocument()
      act(() => vi.advanceTimersByTime(1))
      expect(within(button).getByLabelText('copy')).toBeInTheDocument()
    })

    it('leaves no timer pending after unmount', () => {
      // Arrange
      const { button, unmount } = renderCopyButton()
      fireEvent.click(button)
      // antd holds a module-level timer for 100ms after any click, which no unmount clears.
      act(() => vi.advanceTimersByTime(100))
      expect(vi.getTimerCount()).toBeGreaterThan(0)

      // Act
      unmount()

      // Assert
      expect(vi.getTimerCount()).toBe(0)
    })
  })

  it('does not render panel export button by default', () => {
    const activities = [createActivity({ id: 2 })]

    render(
      <App>
        <ActivityLogTimeline
          activities={activities}
          isLoading={false}
          totalCount={1}
        />
      </App>,
    )

    expect(
      screen.queryByRole('button', { name: /Export activity history/i }),
    ).not.toBeInTheDocument()
  })

  it('renders export modal when isExportOpen is true', () => {
    const activities = [createActivity({ id: 2 })]

    render(
      <App>
        <ActivityLogTimeline
          activities={activities}
          isLoading={false}
          totalCount={1}
          isExportOpen={true}
        />
      </App>,
    )

    expect(screen.getByText('Export Activity History')).toBeInTheDocument()
  })

  it('opens export modal when showExportButton is enabled and clicked', async () => {
    const user = userEvent.setup()
    const activities = [createActivity({ id: 2 })]

    render(
      <App>
        <ActivityLogTimeline
          activities={activities}
          isLoading={false}
          totalCount={1}
          showExportButton={true}
        />
      </App>,
    )

    const exportBtn = screen.getByRole('button', {
      name: /Export activity history/i,
    })
    expect(exportBtn).toBeInTheDocument()
    await user.click(exportBtn)

    expect(screen.getByText('Export Activity History')).toBeInTheDocument()
  })

  it('shows the compare action when an earlier event of the same type exists and opens the compare modal on click', async () => {
    const user = userEvent.setup()
    const activities = [
      createActivity({
        id: 4,
        eventType: 'TeamDetailsUpdatedEvent',
        summary: 'Team Details Updated',
        timestamp: asInstant('2026-04-01T11:00:00Z'),
      }),
      createActivity({
        id: 3,
        eventType: 'TeamDeactivatedEvent',
        summary: 'Team Deactivated',
        timestamp: asInstant('2026-04-01T10:00:00Z'),
      }),
      createActivity({
        id: 2,
        eventType: 'TeamDetailsUpdatedEvent',
        summary: 'Team Details Updated',
        timestamp: asInstant('2026-04-01T09:00:00Z'),
      }),
    ]

    render(
      <App>
        <ActivityLogTimeline
          activities={activities}
          isLoading={false}
          totalCount={3}
        />
      </App>,
    )

    // act-3 is selected by default; act-1 is the earlier event of its type
    const compareButtons = screen.getAllByRole('button', {
      name: /Compare changes/i,
    })
    expect(compareButtons).toHaveLength(1)

    await user.click(compareButtons[0])
    expect(screen.getByText('Compare Event Payloads')).toBeInTheDocument()
  })

  it('shows the compare action against an earlier version of the same event', () => {
    const activities = [
      createActivity({
        id: 3,
        eventType: 'ProjectReparentedEventV2',
        eventVersion: '2.0',
        timestamp: asInstant('2026-04-01T10:00:00Z'),
      }),
      createActivity({
        id: 2,
        eventType: 'ProjectReparentedEvent',
        timestamp: asInstant('2026-04-01T09:00:00Z'),
      }),
    ]

    render(
      <App>
        <ActivityLogTimeline
          activities={activities}
          isLoading={false}
          totalCount={2}
        />
      </App>,
    )

    expect(
      screen.getByRole('button', { name: /Compare changes/i }),
    ).toBeInTheDocument()
  })

  it('does not show the compare action when only events of other types precede it', () => {
    const activities = [
      createActivity({
        id: 3,
        eventType: 'TeamDetailsUpdatedEvent',
        summary: 'Team Details Updated',
        timestamp: asInstant('2026-04-01T10:00:00Z'),
      }),
      createActivity({
        id: 2,
        eventType: 'TeamCreatedEvent',
        summary: 'Team Created',
        timestamp: asInstant('2026-04-01T09:00:00Z'),
      }),
    ]

    render(
      <App>
        <ActivityLogTimeline
          activities={activities}
          isLoading={false}
          totalCount={2}
        />
      </App>,
    )

    expect(
      screen.queryByRole('button', { name: /Compare changes/i }),
    ).not.toBeInTheDocument()
  })

  it('does not compare an event with the same kind of event raised on another record', () => {
    const activities = [
      createActivity({
        id: 3,
        eventType: 'ProductReparentedEventV2',
        aggregateType: 'Product',
        aggregateId: 'child-a',
        isRelated: true,
        timestamp: asInstant('2026-04-01T10:00:00Z'),
      }),
      createActivity({
        id: 2,
        eventType: 'ProductReparentedEventV2',
        aggregateType: 'Product',
        aggregateId: 'child-b',
        isRelated: true,
        timestamp: asInstant('2026-04-01T09:00:00Z'),
      }),
    ]

    render(
      <App>
        <ActivityLogTimeline
          activities={activities}
          isLoading={false}
          totalCount={2}
        />
      </App>,
    )

    expect(
      screen.queryByRole('button', { name: /Compare changes/i }),
    ).not.toBeInTheDocument()
  })

  it('labels an entry with the part of the record it belongs to', () => {
    // Arrange
    const activities = [
      createActivity({ id: 2, aggregateId: 'version-2' }),
      createActivity({ id: 1, aggregateId: 'record' }),
    ]

    // Act
    render(
      <ActivityLogTimeline
        activities={activities}
        isLoading={false}
        entryContext={(entry) =>
          entry.aggregateId === 'version-2' ? 'version 2' : undefined
        }
      />,
    )

    // Assert
    expect(screen.getAllByText('· version 2')).toHaveLength(1)
  })

  it('names and links the record a related entry was raised on', () => {
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 2,
            eventType: 'ProductReparentedEventV2',
            summary: 'Product Reparented',
            aggregateType: 'Product',
            isRelated: true,
            raisedOn: { id: 'child-id', key: 12, name: 'Storefront Web' },
          }),
        ]}
        isLoading={false}
        raisedOnHref={(record) => `/product-management/products/${record.key}`}
      />,
    )

    expect(screen.getByText('· on Storefront Web')).toBeInTheDocument()
    expect(
      screen.getByRole('link', { name: 'Storefront Web' }),
    ).toHaveAttribute('href', '/product-management/products/12')
  })

  it('describes a related entry whose record could not be resolved', () => {
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 2,
            aggregateType: 'ProjectPortfolio',
            isRelated: true,
          }),
        ]}
        isLoading={false}
      />,
    )

    expect(
      screen.getByText('· on another project portfolio'),
    ).toBeInTheDocument()
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
  })

  it.each([
    ['an owner change', 'RecordOwnership'],
    ['a web link change', 'Link'],
  ])('does not mark %s as raised on another record', (_, aggregateType) => {
    // Act
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 2,
            aggregateType,
            isRelated: true,
          }),
        ]}
        isLoading={false}
      />,
    )

    // Assert
    expect(screen.queryByText(/^· on /)).not.toBeInTheDocument()
    expect(screen.queryByText('Raised on:')).not.toBeInTheDocument()
  })

  it('does not mark an entry raised on the record itself', () => {
    render(
      <ActivityLogTimeline
        activities={[createActivity({ id: 2, isRelated: false })]}
        isLoading={false}
      />,
    )

    expect(screen.queryByText(/^· on /)).not.toBeInTheDocument()
    expect(screen.queryByText('Raised on:')).not.toBeInTheDocument()
  })

  it('matches a search against the record a related entry was raised on', async () => {
    const user = userEvent.setup()
    const activities = [
      createActivity({
        id: 2,
        summary: 'Product Reparented',
        isRelated: true,
        raisedOn: { id: 'child-id', key: 12, name: 'Storefront Web' },
      }),
      createActivity({ id: 3, summary: 'Team Created' }),
    ]

    render(<ActivityLogTimeline activities={activities} isLoading={false} />)

    await user.type(
      screen.getByPlaceholderText('Search events, actors, or types...'),
      'storefront',
    )

    expect(
      screen.getAllByText('Product Reparented').length,
    ).toBeGreaterThanOrEqual(1)
    expect(screen.queryByText('Team Created')).not.toBeInTheDocument()
  })

  it('does not show the compare action when viewing the oldest/initial event', () => {
    const activities = [
      createActivity({
        id: 2,
        eventType: 'TeamCreatedEvent',
        summary: 'Team Created',
      }),
    ]

    render(
      <App>
        <ActivityLogTimeline
          activities={activities}
          isLoading={false}
          totalCount={1}
        />
      </App>,
    )

    expect(
      screen.queryByRole('button', { name: /Compare changes/i }),
    ).not.toBeInTheDocument()
  })
  it('names the connected application a change was made through by its host', () => {
    render(
      <ActivityLogTimeline
        activities={[
          createActivity({
            id: 2,
            clientId: 'https://agent.acme.example/oauth/client-metadata.json',
          }),
        ]}
        isLoading={false}
      />,
    )

    expect(screen.getByText('via agent.acme.example')).toBeInTheDocument()
  })

  it('names no application for a change made directly', () => {
    render(
      <ActivityLogTimeline
        activities={[createActivity({ id: 2 })]}
        isLoading={false}
      />,
    )

    expect(screen.queryByText(/^via /)).not.toBeInTheDocument()
  })

  it('finds a change by the host of the application it was made through', () => {
    const activity = createActivity({
      clientId: 'https://agent.acme.example/oauth/client-metadata.json',
    })

    expect(isActivityMatchingQuery(activity, 'acme.example')).toBe(true)
    expect(isActivityMatchingQuery(createActivity(), 'acme.example')).toBe(
      false,
    )
  })

  it.each([
    ['https://agent.acme.example/metadata.json', 'agent.acme.example'],
    [
      'https://agent.acme.example:8443/metadata.json',
      'agent.acme.example:8443',
    ],
    ['not a url', 'not a url'],
  ])('shows client id %s as %s', (clientId, expected) => {
    expect(clientHost(clientId)).toBe(expected)
  })
})
