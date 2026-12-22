/**
 * A version state as people say it: a Proposed version is the model's draft, and the Active one its current
 * version, whatever the API calls them.
 */
export const versionStateLabel = (state: string | undefined): string => {
  switch (state) {
    case 'Proposed':
      return 'Draft'
    case 'Active':
      return 'Current'
    default:
      return state ?? ''
  }
}
