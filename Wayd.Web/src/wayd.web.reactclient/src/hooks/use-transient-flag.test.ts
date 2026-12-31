// @vitest-environment jsdom
import { renderHook, act } from '@testing-library/react'
import { useTransientFlag } from '.'

describe('useTransientFlag', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  it('is off until raised, then turns itself off after 2 seconds', () => {
    // Arrange
    const { result } = renderHook(() => useTransientFlag())
    expect(result.current[0]).toBe(false)

    // Act
    act(() => result.current[1]())

    // Assert
    act(() => vi.advanceTimersByTime(1999))
    expect(result.current[0]).toBe(true)
    act(() => vi.advanceTimersByTime(1))
    expect(result.current[0]).toBe(false)
  })

  it('stays on for the full time again when raised while on', () => {
    // Arrange
    const { result } = renderHook(() => useTransientFlag())
    act(() => result.current[1]())
    act(() => vi.advanceTimersByTime(1500))

    // Act
    act(() => result.current[1]())

    // Assert
    act(() => vi.advanceTimersByTime(1999))
    expect(result.current[0]).toBe(true)
    act(() => vi.advanceTimersByTime(1))
    expect(result.current[0]).toBe(false)
  })

  it('leaves no timer pending after unmount', () => {
    // Arrange
    const { result, unmount } = renderHook(() => useTransientFlag())
    act(() => result.current[1]())
    expect(vi.getTimerCount()).toBe(1)

    // Act
    unmount()

    // Assert
    expect(vi.getTimerCount()).toBe(0)
  })
})
