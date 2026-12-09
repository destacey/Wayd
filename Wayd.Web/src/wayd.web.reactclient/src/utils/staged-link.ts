import { instantTime, type Instant } from './instant'

/**
 * Whether a staged identity link — a tenant or provider migration, or an
 * admin-created user's first sign-in — can still be completed by the user's
 * sign-in. Matches the API: a link with no expiry is expired, and one is still
 * open at the moment it expires.
 */
export const isStagedLinkOpen = (
  expiresAt: Instant | null | undefined,
  now: number,
): boolean => !!expiresAt && instantTime(expiresAt) >= now
