'use client'

import { useEffect, useRef, useState } from 'react'

const TRANSIENT_FLAG_MS = 2000

/**
 * A flag that turns itself off 2 seconds after it is raised, for brief confirmations such as a
 * "Copied" indicator. Raising it while it is on gives it the full time again.
 *
 * @returns The flag, and the function that raises it.
 */
export const useTransientFlag = (): [isOn: boolean, raise: () => void] => {
  const [isOn, setIsOn] = useState(false)
  const timerRef = useRef<ReturnType<typeof setTimeout> | undefined>(undefined)

  useEffect(() => () => clearTimeout(timerRef.current), [])

  const raise = () => {
    clearTimeout(timerRef.current)
    setIsOn(true)
    timerRef.current = setTimeout(() => setIsOn(false), TRANSIENT_FLAG_MS)
  }

  return [isOn, raise]
}
