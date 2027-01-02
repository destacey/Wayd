import { act } from '@testing-library/react'

/** Sets the clock to `now`. Only the clock and intervals are faked, so user events and antd still run. */
export const startClockAt = (now: Date) =>
  vi.useFakeTimers({ now, toFake: ['Date', 'setInterval', 'clearInterval'] })

/**
 * Sets the clock to half a minute before midnight at the end of a day in the viewer's zone, `month` counted
 * from 1. For another zone, give {@link startClockAt} the instant.
 */
export const startJustBeforeMidnight = (
  year: number,
  month: number,
  day: number,
) => startClockAt(new Date(year, month - 1, day, 23, 59, 30))

/** Lets a minute pass, which takes the clock past midnight and ticks `useToday`. */
export const passMidnight = () => act(() => vi.advanceTimersByTime(60_000))
