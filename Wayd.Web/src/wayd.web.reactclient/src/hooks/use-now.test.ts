// @vitest-environment jsdom
import { act, renderHook } from '@testing-library/react'
import { useNow } from './use-now'

const START = new Date('2026-11-11T12:00:00Z')

describe('useNow', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(START)
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('moves forward once the interval has passed', () => {
    // Arrange
    const { result } = renderHook(() => useNow(1000))
    const before = result.current

    // Act
    act(() => vi.advanceTimersByTime(1000))

    // Assert
    expect(before).toEqual(START)
    expect(result.current).toEqual(new Date(START.getTime() + 1000))
  })

  it('stops its timer on unmount', () => {
    // Arrange
    const { unmount } = renderHook(() => useNow())

    // Act
    unmount()

    // Assert
    expect(vi.getTimerCount()).toBe(0)
  })
})
