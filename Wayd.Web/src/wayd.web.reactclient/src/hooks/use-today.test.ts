// @vitest-environment jsdom
import { act, renderHook } from '@testing-library/react'
import { useToday } from './use-today'

describe('useToday', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('moves to the next day at midnight in the time zone, not before', () => {
    // Arrange
    // 10:58:30 UTC is a minute and a half before midnight in Auckland (UTC+13).
    vi.setSystemTime(new Date('2026-03-10T10:58:30Z'))
    const { result } = renderHook(() => useToday('Pacific/Auckland'))

    // Act
    act(() => vi.advanceTimersByTime(60_000))
    const beforeMidnight = result.current
    act(() => vi.advanceTimersByTime(60_000))

    // Assert
    expect(beforeMidnight).toBe('2026-03-10')
    expect(result.current).toBe('2026-03-11')
  })

  it("moves at the viewer's midnight without a time zone", () => {
    // Arrange
    vi.setSystemTime(new Date(2026, 2, 10, 23, 59, 30))
    const { result } = renderHook(() => useToday(undefined))
    const before = result.current

    // Act
    act(() => vi.advanceTimersByTime(60_000))

    // Assert
    expect(before).toBe('2026-03-10')
    expect(result.current).toBe('2026-03-11')
  })
})
