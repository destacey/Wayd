'use client'

import { useEffect, useEffectEvent } from 'react'
import { useMessage } from '@/src/components/contexts/messaging'
import { apiErrorMessage } from '@/src/utils'

/**
 * Toasts once when a list starts failing to load, for a page whose grid
 * refresh is the retry. Each failed poll brings a new error object, so keying
 * on the error itself would toast every polling interval.
 */
export const useLoadFailureToast = (error: unknown, fallback: string) => {
  const messageApi = useMessage()
  const failed = error !== undefined
  const report = useEffectEvent(() =>
    messageApi.error(apiErrorMessage(error, fallback)),
  )

  useEffect(() => {
    if (failed) report()
  }, [failed])
}
