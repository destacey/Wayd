import { asInstant } from '@/src/utils/instant'
import { isLockedOut } from './is-locked-out'

describe('isLockedOut', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-11-11T12:00:00Z'))
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it.each([
    ['no lockout', undefined, false],
    ['a lockout that has ended', asInstant('2026-11-11T11:59:59Z'), false],
    ['a lockout still running', asInstant('2026-11-11T12:00:01Z'), true],
  ])('reads %s', (_name, lockoutEnd, expected) => {
    // Arrange
    const user = { lockoutEnd }

    // Act
    const result = isLockedOut(user)

    // Assert
    expect(result).toBe(expected)
  })
})
