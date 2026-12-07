import { toApiResponseError } from '@/src/utils'

/**
 * What to tell someone whose deliverable change failed because what they are
 * looking at is out of date, or `undefined` for any other failure. A 409 means
 * another change to the project saved first, and a 404 that the deliverable
 * was deleted; both say to reload rather than repeating the server's text.
 */
export const staleDeliverableMessage = (error: unknown): string | undefined => {
  switch (toApiResponseError(error)?.status) {
    case 409:
      return 'The project changed since you opened it. Reload it and try again.'
    case 404:
      return 'This deliverable no longer exists. Reload the project.'
    default:
      return undefined
  }
}
