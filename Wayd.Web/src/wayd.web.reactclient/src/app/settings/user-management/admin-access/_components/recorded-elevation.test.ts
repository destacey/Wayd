import type { RecordedElevationDto } from '@/src/services/api/wayd.schemas'
import { formatDateTime } from '@/src/components/common/wayd-grid'
import { asInstant } from '@/src/utils/instant'
import { areasText, endingText, personName } from './recorded-elevation'

const alex = { id: 'u-1', name: 'Alex Adams' }

const elevation = (
  change: Partial<RecordedElevationDto> = {},
): RecordedElevationDto => ({
  id: 1,
  person: alex,
  areas: [{ code: 'Roadmaps', name: 'Roadmaps' }],
  reason: 'Clean up after a leaver',
  startedAt: asInstant('2026-12-20T09:00:00Z'),
  endsAt: asInstant('2026-12-20T10:00:00Z'),
  ...change,
})

describe('personName', () => {
  it('says when the account has no name, or is gone', () => {
    // Arrange / Act / Assert
    expect(personName(alex)).toBe('Alex Adams')
    expect(personName({ id: 'u-8', name: '' })).toBe('Unnamed user')
    expect(personName({ id: 'u-9', name: null })).toBe('Deleted user')
  })
})

describe('areasText', () => {
  it('says when an area was added, and nothing for one it started with', () => {
    // Arrange
    const addedAt = asInstant('2026-12-20T09:15:00Z')

    // Act
    const text = areasText(
      elevation({
        areas: [
          { code: 'Roadmaps', name: 'Roadmaps', addedAt: null },
          { code: 'TimeAway', name: 'Time Away', addedAt },
        ],
      }),
    )

    // Assert
    expect(text).toBe(`Roadmaps, Time Away (added ${formatDateTime(addedAt)})`)
  })
})

describe('endingText', () => {
  it.each<[string, Partial<RecordedElevationDto>]>([
    ['', { ending: null }],
    ['Ran out', { ending: 'RanOut' }],
    ['Replaced by a new one', { ending: 'Replaced' }],
    ['Ended early by the person', { ending: 'EndedEarly', endedBy: alex }],
    [
      'Ended early by Sam Smith',
      { ending: 'EndedEarly', endedBy: { id: 'u-2', name: 'Sam Smith' } },
    ],
    ['Ended early by the system', { ending: 'EndedEarly', endedBy: null }],
  ])('reads "%s"', (expected, change) => {
    // Arrange / Act / Assert
    expect(endingText(elevation(change))).toBe(expected)
  })
})
