'use client'

import {
  ComponentType,
  memo,
  PropsWithChildren,
  useEffect,
  useSyncExternalStore,
} from 'react'
import { App, Flex, Grid, Layout, Typography } from 'antd'
import { usePathname, useRouter } from 'next/navigation'
import AppHeader from './app-header'
import AppSideNav from './menu/app-side-nav'
import { ThemeProvider } from '../../components/contexts/theme'
import useTheme from '../../components/contexts/theme'
import { MenuToggleProvider } from '../../components/contexts/menu-toggle'
import { AuthProvider } from '../../components/contexts/auth'
import {
  ElevationPage,
  ElevationProvider,
} from '../../components/contexts/elevation'
import { MessageProvider } from '../../components/contexts/messaging'
import LoginPage from '../login/page'
import LogoutPage from '../logout/page'
import SetupPage from '../setup/page'
import { isAuthActive } from '@/src/services/auth-storage'
import { storeReturnUrl, takeReturnUrl } from '../../utils/return-url'
import { replaceWithFullReload } from '../../utils/window-utils'
import { AuthPage, isAuthPage } from '../../utils/auth-pages'

const { Content } = Layout
const { useBreakpoint } = Grid
const { Link, Text } = Typography

/** Pages that run without the header and side nav, for a signed-in user too. */
const SHELL_FREE_PATHS = new Set(['/oauth/consent'])

/** What the gate renders on each auth page while signed out. */
const AUTH_PAGE_CONTENT: Record<AuthPage, ComponentType> = {
  '/login': LoginPage,
  '/logout': LogoutPage,
  '/setup': SetupPage,
}

/**
 * Shown on any other page while signed out, until the navigation to /login
 * completes; the link is the way on if it never does.
 */
const SignInRedirect = () => (
  <Flex vertical align="center" justify="center" style={{ minHeight: '100vh' }}>
    <Text>Redirecting to sign in…</Text>
    <Link href="/login">Sign in</Link>
  </Flex>
)

const AppContent = memo(({ children }: PropsWithChildren) => {
  const screens = useBreakpoint()
  const isMobile = !screens.md
  const router = useRouter()
  const { currentTheme } = useTheme()

  // Sign-in navigates to the stored URL itself; this catches a session that
  // arrived another way, such as a sign-in in another tab.
  useEffect(() => {
    const returnUrl = takeReturnUrl()
    if (returnUrl) {
      router.replace(returnUrl)
    }
  }, [router])

  return (
    <ElevationProvider>
      <Layout className={`app-theme-${currentTheme}`}>
        <AppHeader />
        <Layout hasSider className="app-main-layout">
          <AppSideNav isMobile={isMobile} />
          {/* A scroll container and nothing more. Pages that want gutters opt in
            with `.page-gutters`; record pages and the full-viewport auth pages
            run edge-to-edge. Padding here would inset both, and a child cannot
            reliably un-pad its parent. */}
          <Content className="app-main-content">
            <ElevationPage>{children}</ElevationPage>
          </Content>
        </Layout>
      </Layout>
    </ElevationProvider>
  )
})

AppContent.displayName = 'AppContent'

/**
 * A page without the app shell. Reached while signed in, it has no AppContent
 * to consume the stored return URL, so it drops it: left behind, the URL would
 * send the next visit to any shell page back here, after it has gone stale.
 */
const ShellFreeContent = ({ children }: PropsWithChildren) => {
  useEffect(() => {
    takeReturnUrl()
  }, [])

  return children
}

const AppProviders = ({ children }: PropsWithChildren) => (
  <ThemeProvider>
    <MenuToggleProvider>
      <App>
        <MessageProvider>{children}</MessageProvider>
      </App>
    </MenuToggleProvider>
  </ThemeProvider>
)

// Re-checks auth state whenever another tab writes or clears the Wayd JWT, so a
// sign-in in one tab does not leave another stuck on /login until refresh.
const subscribeAuthStorage = (callback: () => void) => {
  const handler = (event: StorageEvent) => {
    if (event.key === null || event.key.startsWith('wayd.local.')) {
      callback()
    }
  }
  window.addEventListener('storage', handler, { passive: true })
  return () => window.removeEventListener('storage', handler)
}
const getAuthSnapshot = () => isAuthActive()
const getAuthServerSnapshot = () => false

/**
 * Renders the app when a Wayd JWT is in storage. Otherwise renders the auth
 * page at this path, or sends the visitor to /login with a full load: only
 * /login's Content-Security-Policy lets the browser reach an identity
 * provider, so the login page cannot sign anyone in at another path.
 *
 * Do not gate on MSAL state. The Wayd JWT is the session; MSAL is only how
 * the login page acquires the first token through /api/auth/exchange. An
 * Entra session cookie outlives a Wayd logout,
 * so gating on it would sign a user straight back in after signing out.
 */
const AuthGate = ({ children }: PropsWithChildren) => {
  const pathname = usePathname()
  const auth = useSyncExternalStore(
    subscribeAuthStorage,
    getAuthSnapshot,
    getAuthServerSnapshot,
  )

  useEffect(() => {
    if (auth || !pathname || isAuthPage(pathname)) return
    storeReturnUrl()
    replaceWithFullReload('/login')
  }, [auth, pathname])

  if (auth) {
    return (
      <AppProviders>
        <AuthProvider>
          {pathname && SHELL_FREE_PATHS.has(pathname) ? (
            <ShellFreeContent>{children}</ShellFreeContent>
          ) : (
            <AppContent>{children}</AppContent>
          )}
        </AuthProvider>
      </AppProviders>
    )
  }

  if (isAuthPage(pathname)) {
    const AuthPageContent = AUTH_PAGE_CONTENT[pathname]
    return <AuthPageContent />
  }

  return <SignInRedirect />
}

export default AuthGate
