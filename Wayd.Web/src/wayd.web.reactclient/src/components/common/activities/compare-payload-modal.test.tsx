import { act, render, screen, fireEvent, within } from '@testing-library/react'
import {
  ActivityCategory,
  ActivityLogDto,
  EventActorKind,
} from '@/src/services/api/wayd.schemas'
import ComparePayloadModal, {
  computePayloadDiff,
} from './compare-payload-modal'
import { asInstant } from '@/src/utils/instant'
import { asCalendarDate } from '@/src/utils/calendar-date'

const mockSuccess = vi.fn()
vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  const MockModal = ({ title, open, children }: any) =>
    open ? (
      <div role="dialog">
        <div>{title}</div>
        {children}
      </div>
    ) : null
  MockModal.displayName = 'MockModal'

  return {
    ...actual,
    // Stubs the component only; nothing here calls Modal's static methods.
    Modal: MockModal as unknown as typeof actual.Modal,
    // Only useApp is read, and only for the message it shows.
    App: {
      ...actual.App,
      useApp: () => ({
        message: {
          success: mockSuccess,
        },
      }),
    } as unknown as typeof actual.App,
  }
})

const createActivity = (
  overrides: Partial<ActivityLogDto> = {},
): ActivityLogDto => ({
  id: 1,
  eventType: 'TeamUpdatedEvent',
  category: ActivityCategory.Updated,
  domainArea: 'Organization',
  aggregateType: 'Team',
  aggregateId: '22222222-2222-2222-2222-222222222222',
  actorKind: EventActorKind.User,
  timestamp: asInstant('2026-04-01T10:00:00Z'),
  eventVersion: '1.0',
  payload: JSON.stringify({
    name: 'New Core Team',
    code: 'CORE',
    description: 'Updated description',
  }),
  summary: 'Team Updated',
  isRelated: false,
  ...overrides,
})

describe('computePayloadDiff helper', () => {
  it('correctly identifies modified, added, removed, and unchanged properties', () => {
    const prev = {
      name: 'Old Team',
      code: 'CORE',
      extra: 'will be removed',
    }
    const curr = {
      name: 'New Team',
      code: 'CORE',
      newProp: 'freshly added',
    }

    const diff = computePayloadDiff(prev, curr)

    const nameDiff = diff.find((d) => d.key === 'name')
    expect(nameDiff).toBeDefined()
    expect(nameDiff?.status).toBe('changed')
    expect(nameDiff?.previousValue).toBe('Old Team')
    expect(nameDiff?.currentValue).toBe('New Team')

    const codeDiff = diff.find((d) => d.key === 'code')
    expect(codeDiff?.status).toBe('unchanged')

    const extraDiff = diff.find((d) => d.key === 'extra')
    expect(extraDiff?.status).toBe('removed')

    const newDiff = diff.find((d) => d.key === 'newProp')
    expect(newDiff?.status).toBe('added')
  })

  it('excludes metadata properties by default', () => {
    const prev = {
      name: 'Team A',
      id: 'uuid-1',
      eventId: 'evt-1',
      actor: { kind: 'user' },
      timestamp: asCalendarDate('2026-01-01'),
    }
    const curr = {
      name: 'Team B',
      id: 'uuid-1',
      eventId: 'evt-2',
      actor: { kind: 'user' },
      timestamp: asCalendarDate('2026-01-02'),
    }

    const diffNoMeta = computePayloadDiff(prev, curr, false)
    expect(diffNoMeta.map((d) => d.key)).toEqual(['name'])

    const diffWithMeta = computePayloadDiff(prev, curr, true)
    expect(diffWithMeta.map((d) => d.key)).toContain('eventId')
  })
})

describe('ComparePayloadModal component', () => {
  const prevActivity = createActivity({
    id: 2,
    eventType: 'TeamUpdatedEvent',
    summary: 'Team Updated',
    timestamp: asInstant('2026-04-01T09:00:00Z'),
    payload: JSON.stringify({
      name: 'Old Core Team',
      code: 'CORE',
      description: null,
    }),
  })

  const currActivity = createActivity({
    id: 3,
    eventType: 'TeamUpdatedEvent',
    summary: 'Team Updated',
    timestamp: asInstant('2026-04-01T10:00:00Z'),
    payload: JSON.stringify({
      name: 'New Core Team',
      code: 'CORE',
      description: 'Now has description',
    }),
  })

  it('renders modal with base and target event cards', () => {
    render(
      <ComparePayloadModal
        open={true}
        onClose={vi.fn()}
        currentActivity={currActivity}
        previousActivity={prevActivity}
        allActivities={[currActivity, prevActivity]}
      />,
    )

    expect(screen.getByText('Compare Event Payloads')).toBeInTheDocument()
    expect(screen.getByText('BASE (EARLIER EVENT):')).toBeInTheDocument()
    expect(screen.getByText('TARGET (CURRENT EVENT):')).toBeInTheDocument()
    expect(screen.getAllByText('Team Updated')).toHaveLength(1)
  })

  it('compares only against earlier events of the same type', () => {
    const otherType = createActivity({
      id: 4,
      eventType: 'TeamDeactivatedEvent',
      summary: 'Team Deactivated',
      timestamp: asInstant('2026-04-01T09:30:00Z'),
      payload: JSON.stringify({ name: 'Deactivated Payload' }),
    })
    const oldest = createActivity({
      id: 5,
      eventType: 'TeamUpdatedEvent',
      timestamp: asInstant('2026-04-01T08:00:00Z'),
      payload: JSON.stringify({ name: 'Oldest Core Team' }),
    })

    render(
      <ComparePayloadModal
        open={true}
        onClose={vi.fn()}
        currentActivity={currActivity}
        allActivities={[currActivity, otherType, prevActivity, oldest]}
      />,
    )

    // The nearest earlier event is of another type, so the base is the nearest of the same type
    expect(screen.getByText('Old Core Team')).toBeInTheDocument()
    expect(screen.queryByText('Deactivated Payload')).not.toBeInTheDocument()

    fireEvent.mouseDown(screen.getByRole('combobox'))
    expect(screen.getAllByRole('option')).toHaveLength(2)
  })

  it('compares only against earlier events raised on the same record', () => {
    const otherRecord = createActivity({
      id: 6,
      eventType: 'TeamUpdatedEvent',
      aggregateId: '33333333-3333-3333-3333-333333333333',
      isRelated: true,
      timestamp: asInstant('2026-04-01T09:30:00Z'),
      payload: JSON.stringify({ name: 'Another Record Payload' }),
    })

    render(
      <ComparePayloadModal
        open={true}
        onClose={vi.fn()}
        currentActivity={currActivity}
        allActivities={[currActivity, otherRecord, prevActivity]}
      />,
    )

    // The nearest earlier event of the type belongs to another record, so the base skips it
    expect(screen.getByText('Old Core Team')).toBeInTheDocument()
    expect(screen.queryByText('Another Record Payload')).not.toBeInTheDocument()

    // One comparable event leaves nothing to choose between, so no picker is offered
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
  })

  it('marks a comparison between different versions of an event', () => {
    const v1 = createActivity({
      id: 7,
      eventType: 'TeamReparentedEvent',
      timestamp: asInstant('2026-04-01T09:00:00Z'),
    })
    const v2 = createActivity({
      id: 8,
      eventType: 'TeamReparentedEventV2',
      eventVersion: '2.0',
      timestamp: asInstant('2026-04-01T10:00:00Z'),
    })

    render(
      <ComparePayloadModal
        open={true}
        onClose={vi.fn()}
        currentActivity={v2}
        allActivities={[v2, v1]}
      />,
    )

    expect(
      screen.getByText(
        'Comparing different versions of this event: v1.0 and v2.0',
      ),
    ).toBeInTheDocument()
    expect(screen.getByText('v1.0')).toBeInTheDocument()
    expect(screen.getByText('v2.0')).toBeInTheDocument()
  })

  it('does not mark a comparison between events of the same version', () => {
    render(
      <ComparePayloadModal
        open={true}
        onClose={vi.fn()}
        currentActivity={currActivity}
        previousActivity={prevActivity}
      />,
    )

    expect(
      screen.queryByText(/Comparing different versions/),
    ).not.toBeInTheDocument()
  })

  it('displays modified fields in table diff', () => {
    render(
      <ComparePayloadModal
        open={true}
        onClose={vi.fn()}
        currentActivity={currActivity}
        previousActivity={prevActivity}
      />,
    )

    // Name was changed
    expect(screen.getByText('Old Core Team')).toBeInTheDocument()
    expect(screen.getByText('New Core Team')).toBeInTheDocument()

    // Description was changed
    expect(screen.getByText('Now has description')).toBeInTheDocument()

    const modifiedTags = screen.getAllByText('Modified')
    expect(modifiedTags.length).toBeGreaterThanOrEqual(1)
  })

  it('toggles between visual diff and raw JSON diff', () => {
    render(
      <ComparePayloadModal
        open={true}
        onClose={vi.fn()}
        currentActivity={currActivity}
        previousActivity={prevActivity}
      />,
    )

    const rawJsonTab = screen.getByText('Raw JSON Diff')
    fireEvent.click(rawJsonTab)

    expect(screen.getByText('Previous Event Payload')).toBeInTheDocument()
    expect(screen.getByText('Current Event Payload')).toBeInTheDocument()
  })

  describe.each([
    { indicator: 'previous payload', buttonIndex: 0 },
    { indicator: 'current payload', buttonIndex: 1 },
  ])('the copied indicator of the $indicator', ({ buttonIndex }) => {
    const renderCopyButton = () => {
      vi.spyOn(navigator.clipboard, 'writeText').mockResolvedValue(undefined)
      const { unmount } = render(
        <ComparePayloadModal
          open={true}
          onClose={vi.fn()}
          currentActivity={currActivity}
          previousActivity={prevActivity}
        />,
      )
      fireEvent.click(screen.getByText('Raw JSON Diff'))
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

  it('handles empty or malformed payload gracefully', () => {
    const emptyPrev = createActivity({
      id: 9,
      payload: '',
    })
    const emptyCurr = createActivity({
      id: 10,
      payload: 'invalid-json',
    })

    render(
      <ComparePayloadModal
        open={true}
        onClose={vi.fn()}
        currentActivity={emptyCurr}
        previousActivity={emptyPrev}
      />,
    )

    expect(screen.getByText('Compare Event Payloads')).toBeInTheDocument()
  })
})
