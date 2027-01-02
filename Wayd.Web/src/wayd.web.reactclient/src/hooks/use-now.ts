import { useEffect, useState } from 'react'

const MINUTE_MS = 60_000

/**
 * The current time, refreshed every `intervalMs`. Use it in place of `new Date()` during render, which the
 * React Compiler may cache, so that ages and expiries stay right on a page left open.
 */
export const useNow = (intervalMs: number = MINUTE_MS): Date => {
  const [now, setNow] = useState(() => new Date())

  useEffect(() => {
    const timer = setInterval(() => setNow(new Date()), intervalMs)
    return () => clearInterval(timer)
  }, [intervalMs])

  return now
}
