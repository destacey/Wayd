import { act } from '@testing-library/react'

/**
 * Sets the clock to half a minute before midnight at the end of a day in the viewer's zone, `month` counted
 * from 1. Only the clock and intervals are faked, so user events and antd still run.
 */
export const startJustBeforeMidnight = (
  year: number,
  month: number,
  day: number,
) =>
  vi.useFakeTimers({
    now: new Date(year, month - 1, day, 23, 59, 30),
    toFake: ['Date', 'setInterval', 'clearInterval'],
  })

/** Lets a minute pass, which takes the clock past midnight and ticks `useToday`. */
export const passMidnight = () => act(() => vi.advanceTimersByTime(60_000))
