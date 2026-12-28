import { ElevationPollingInterval } from '@/src/store/features/user-management/elevation-api'

/**
 * Keeps a query current while the page is in use: nothing announces another
 * person's access being turned on or running out. Opening the page, or going back
 * to a page of the history, asks again too rather than trusting the last answer.
 */
export const LIVE_QUERY = {
  pollingInterval: ElevationPollingInterval,
  skipPollingIfUnfocused: true,
  refetchOnFocus: true,
  refetchOnMountOrArgChange: true,
}
