import type { ActivityLogDto } from '@/src/services/api/wayd.schemas'
import { formatDiscussionActivityTitle } from './format-discussion-activity-title'

const activity = (eventType: string, payload: string): ActivityLogDto =>
  ({ eventType, payload, summary: 'The summary' }) as ActivityLogDto

const runbook = { name: 'Runbook', url: 'https://example.com/runbook' }

describe('formatDiscussionActivityTitle', () => {
  it.each([
    ['LinkAddedEvent', runbook, 'Linked link: Runbook'],
    ['LinkRemovedEvent', runbook, 'Removed link: Runbook'],
    [
      'LinkDetailsUpdatedEvent',
      { details: runbook, previous: { ...runbook, name: 'Wiki' } },
      'Updated link: Wiki → Runbook',
    ],
    [
      'LinkDetailsUpdatedEvent',
      {
        details: runbook,
        previous: { ...runbook, url: 'https://example.com/old' },
      },
      'Updated link: Runbook',
    ],
    [
      'IncidentTimelineLinkRecordedEvent',
      { kind: 'workItem', action: 'added', label: 'Fix checkout' },
      'Linked work item: Fix checkout',
    ],
    [
      'IncidentTimelineLinkRecordedEvent',
      { kind: 'generic', action: 'removed', label: 'Runbook' },
      'Removed link: Runbook',
    ],
  ])('names what %s is about: %o', (eventType, payload, expected) => {
    // Act
    const title = formatDiscussionActivityTitle(
      activity(eventType, JSON.stringify(payload)),
    )

    // Assert
    expect(title).toBe(expected)
  })

  it.each([
    ['another event', 'IncidentCreatedEvent', '{}'],
    ['a link event naming no link', 'LinkAddedEvent', '{}'],
    ['a payload that cannot be read', 'LinkAddedEvent', 'not json'],
  ])('uses the summary for %s', (_, eventType, payload) => {
    // Act
    const title = formatDiscussionActivityTitle(activity(eventType, payload))

    // Assert
    expect(title).toBe('The summary')
  })
})
