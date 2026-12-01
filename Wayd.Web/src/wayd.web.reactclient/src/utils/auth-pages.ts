/**
 * The pages a visitor can open without a session: signing in, signing out and
 * first-run setup. The auth gate renders these signed out and sends every other
 * path to /login, and none of them is a place to return to after signing in.
 */
export const AUTH_PAGES = ['/login', '/logout', '/setup'] as const

/** One of {@link AUTH_PAGES}. */
export type AuthPage = (typeof AUTH_PAGES)[number]

/** Whether `pathname` is one of the pages a visitor can open without a session. */
export const isAuthPage = (pathname: string | null): pathname is AuthPage =>
  pathname !== null && (AUTH_PAGES as readonly string[]).includes(pathname)
