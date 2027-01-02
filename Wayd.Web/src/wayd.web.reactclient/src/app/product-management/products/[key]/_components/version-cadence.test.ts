import { asCalendarDate } from '@/src/utils/calendar-date'
import { toInstant } from '@/src/utils/instant'
import { VersionDto } from '@/src/services/api/wayd.schemas'
import dayjs from 'dayjs'
import { countReleasedWithin } from './version-cadence'

const version = (overrides: Partial<VersionDto> = {}): VersionDto =>
  ({
    id: 'r',
    key: 1,
    product: { id: 'p', key: 2, name: 'Checkout' },
    version: '1.0',
    ...overrides,
  }) as VersionDto

const TODAY = asCalendarDate('2026-07-01')

const daysAgo = (days: number) =>
  toInstant(dayjs('2026-07-01T12:00:00').subtract(days, 'day'))

describe('countReleasedWithin', () => {
  it('counts a version shipped inside the window', () => {
    // Arrange / Act
    const count = countReleasedWithin(
      [version({ releasedAt: daysAgo(10) })],
      90,
      TODAY,
    )

    // Assert
    expect(count).toBe(1)
  })

  it('excludes a version shipped before the window', () => {
    // Arrange / Act
    const count = countReleasedWithin(
      [version({ releasedAt: daysAgo(120) })],
      90,
      TODAY,
    )

    // Assert
    expect(count).toBe(0)
  })

  it('includes a version shipped exactly at the window edge', () => {
    // Arrange / Act — ninety days means the last ninety days, not eighty-nine.
    const count = countReleasedWithin(
      [version({ releasedAt: daysAgo(90) })],
      90,
      TODAY,
    )

    // Assert
    expect(count).toBe(1)
  })

  it('ignores versions that have not shipped', () => {
    // Arrange — planned and cut are both real states that carry no released date, and cadence
    // measures what reached people rather than what was intended to.
    const versions = [
      version({ releasedAt: undefined }),
      version({ cutAt: daysAgo(5), releasedAt: undefined }),
      version({ releasedAt: daysAgo(5) }),
    ]

    // Act
    const count = countReleasedWithin(versions, 90, TODAY)

    // Assert
    expect(count).toBe(1)
  })

  it('returns zero when there are no versions at all', () => {
    // Arrange / Act
    expect(countReleasedWithin(undefined, 90, TODAY)).toBe(0)
    expect(countReleasedWithin([], 90, TODAY)).toBe(0)
  })
})
