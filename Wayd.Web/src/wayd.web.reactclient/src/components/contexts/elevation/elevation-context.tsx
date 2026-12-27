'use client'

import {
  createContext,
  Fragment,
  type PropsWithChildren,
  use,
  useCallback,
  useEffect,
  useRef,
  useState,
} from 'react'
import { usePathname } from 'next/navigation'
import useAuth from '@/src/components/contexts/auth'
import { useAppDispatch } from '@/src/hooks'
import { refreshOnce } from '@/src/services/api-fetch'
import type {
  AccessElevationDto,
  ActiveElevationDto,
  ElevationArea,
  ElevationAreaDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '@/src/store/features/apiSlice'
import {
  ElevationPollingInterval,
  useGetElevationQuery,
} from '@/src/store/features/user-management/elevation-api'
import { instantTime } from '@/src/utils/instant'
import { areaForPath } from './area-for-path'
import ElevationForm from './elevation-form'
import { refreshCache } from './refresh-cache'

export interface ElevationContextType {
  /** Whether the server has said which areas there are and what is on. */
  isKnown: boolean
  /** The areas the user's roles let them elevate; empty for most users. */
  availableAreas: ElevationAreaDto[]
  /** The elevation in effect, or null. */
  active: ActiveElevationDto | null
  /**
   * Opens the form that turns admin access on, or adds areas to it while it is
   * on. The area of the page it is opened from starts selected.
   */
  openElevation: () => void
  /** Opens the same form with `area` selected, whatever page it is opened from. */
  openElevationFor: (area: ElevationArea) => void
  /** Changes when the page has to be mounted afresh. */
  pageKey: number
  /** Mounts the page afresh, with nothing cached. */
  reloadPage: () => void
}

export const ElevationContext = createContext<ElevationContextType>({
  isKnown: false,
  availableAreas: [],
  active: null,
  openElevation: () => {},
  openElevationFor: () => {},
  pageKey: 0,
  reloadPage: () => {},
})

/** The least time between checks for an end that the server has yet to reach. */
const END_CHECK_MS = 5_000

/** How long past its end access may stay on screen while the server is asked. */
const END_ANSWER_MS = 5_000

const NO_AREAS: ElevationArea[] = []

/**
 * Knows the signed-in user's timed admin access and keeps this browser in step
 * with it. Whatever changed it (this tab, another browser, or time running
 * out), the access token is refreshed, because pages read permissions from it,
 * and the cache is brought in step, so no private record stays on screen.
 */
export const ElevationProvider = ({ children }: PropsWithChildren) => {
  const { hasPermissionClaim, refreshUser } = useAuth()
  const dispatch = useAppDispatch()
  const pathname = usePathname()
  const [known, setKnown] = useState<AccessElevationDto>()
  // The answer whose access ran out while the server could not be reached. It
  // stays the query's data until a request succeeds, and must not count again.
  const [expired, setExpired] = useState<AccessElevationDto>()
  const [pageKey, setPageKey] = useState(0)
  const [formArea, setFormArea] = useState<{ area?: ElevationArea }>()

  const canElevate = (known?.availableAreas.length ?? 0) > 0
  // Until the first answer it is unknown whether this user can elevate, so a
  // failed first request is tried again. Everyone else asks once.
  const keepAsking = canElevate || !known
  const { data, fulfilledTimeStamp, refetch } = useGetElevationQuery(
    undefined,
    {
      pollingInterval: keepAsking ? ElevationPollingInterval : 0,
      skipPollingIfUnfocused: true,
      refetchOnFocus: keepAsking,
    },
  )

  // Reloading a page clears this query too; the last answer stands until the
  // next, so the indicator does not blink off.
  if (data && data !== known && data !== expired) setKnown(data)

  const active = known?.active ?? null
  const elevatedAreas = active?.areas ?? NO_AREAS

  const lastAreas = useRef<ElevationArea[]>(undefined)
  useEffect(() => {
    if (!known) return
    const last = lastAreas.current
    lastAreas.current = elevatedAreas
    if (!last) return
    const ended = last.filter((area) => !elevatedAreas.includes(area))
    if (ended.length > 0 || elevatedAreas.length > last.length)
      dispatch(refreshCache(ended))
  }, [known, elevatedAreas, dispatch])

  const reloadPage = useCallback(() => {
    dispatch(apiSlice.util.resetApiState())
    setPageKey((key) => key + 1)
  }, [dispatch])

  // Once per answer from the server, so a token that still disagrees after a
  // refresh waits for the next answer rather than being refreshed in a loop.
  const checkedAnswer = useRef<number>(undefined)
  const tokenIsStale =
    known?.availableAreas.some(
      (area) =>
        hasPermissionClaim(area.permission) !==
        (active?.areas.includes(area.code) ?? false),
    ) ?? false
  useEffect(() => {
    if (!tokenIsStale || !fulfilledTimeStamp) return
    if (checkedAnswer.current === fulfilledTimeStamp) return
    checkedAnswer.current = fulfilledTimeStamp
    // apiFetch reports a failed refresh; the next answer tries again.
    refreshOnce()?.then(refreshUser, () => {})
  }, [tokenIsStale, fulfilledTimeStamp, refreshUser])

  // The server says whether access has ended, since this clock may be wrong.
  // Without an answer it ends here, so being offline does not extend it.
  const endsAt = active?.endsAt
  useEffect(() => {
    if (!endsAt) return
    let settled = false
    let deadline: ReturnType<typeof setTimeout>
    const expire = () => {
      if (settled) return
      settled = true
      setExpired(data)
      setKnown((last) => last && { ...last, active: null })
    }
    const timer = setTimeout(
      () => {
        deadline = setTimeout(expire, END_ANSWER_MS)
        void refetch().then(({ isError }) => isError && expire())
      },
      Math.max(instantTime(endsAt) - Date.now() + 1_000, END_CHECK_MS),
    )
    return () => {
      settled = true
      clearTimeout(timer)
      clearTimeout(deadline)
    }
  }, [endsAt, data, fulfilledTimeStamp, refetch])

  const availableAreas = known?.availableAreas ?? []
  const closeForm = () => setFormArea(undefined)

  return (
    <ElevationContext.Provider
      value={{
        isKnown: !!known,
        availableAreas,
        active,
        openElevation: () => setFormArea({ area: areaForPath(pathname) }),
        openElevationFor: (area) => setFormArea({ area }),
        pageKey,
        reloadPage,
      }}
    >
      {children}
      {formArea && known && (
        <ElevationForm
          elevation={known}
          initialArea={formArea.area}
          onFormComplete={closeForm}
          onFormCancel={closeForm}
        />
      )}
    </ElevationContext.Provider>
  )
}

/**
 * Holds the page, so that {@link useReloadOnElevation} can mount it afresh. It
 * has to sit outside every route segment: Next.js keeps showing a not-found
 * page until the path changes or what surrounds it is mounted again.
 */
export const ElevationPage = ({ children }: PropsWithChildren) => {
  const { pageKey } = use(ElevationContext)
  return <Fragment key={pageKey}>{children}</Fragment>
}

/**
 * Loads the page again when the elevated areas change, for a page that has
 * already given up on its record, which may now be visible.
 */
export const useReloadOnElevation = () => {
  const { active, reloadPage } = use(ElevationContext)
  const areas = active?.areas.join() ?? ''
  const shownFor = useRef(areas)
  useEffect(() => {
    if (shownFor.current === areas) return
    shownFor.current = areas
    reloadPage()
  }, [areas, reloadPage])
}
