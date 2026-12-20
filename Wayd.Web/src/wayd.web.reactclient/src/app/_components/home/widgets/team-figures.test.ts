import { daysSince } from './team-figures'
import { asInstant } from '@/src/utils/instant'

describe('daysSince', () => {
  it('counts whole days, never below zero', () => {
    // Arrange
    const now = new Date('2026-11-09T12:00:00Z')

    // Act / Assert
    expect(daysSince(asInstant('2026-11-06T13:00:00Z'), now)).toBe(2)
    expect(daysSince(asInstant('2026-11-10T00:00:00Z'), now)).toBe(0)
  })
})
