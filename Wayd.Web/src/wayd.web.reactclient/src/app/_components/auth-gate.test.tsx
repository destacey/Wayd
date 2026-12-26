// Mocks must precede the import of the component under test.

const mockReplace = vi.fn()
const mockTakeReturnUrl = vi.fn()
const mockNavigate = vi.fn()
let mockPathname = '/'
let mockSignedIn = false

vi.mock('next/navigation', () => ({
  usePathname: () => mockPathname,
  useRouter: () => ({ replace: mockReplace }),
}))

vi.mock('@/src/services/auth-storage', () => ({
  isAuthActive: () => mockSignedIn,
}))

vi.mock(import('@/src/utils/return-url'), async (importOriginal) => ({
  ...(await importOriginal()),
  takeReturnUrl: () => mockTakeReturnUrl(),
}))

vi.mock(import('@/src/utils/window-utils'), async (importOriginal) => ({
  ...(await importOriginal()),
  replaceWithFullReload: (url: string) => mockNavigate(url),
}))

// The shell and the providers each reach the API or the browser; the gate's
// job is only to choose between them.
vi.mock('./app-header', () => ({
  default: () => <div>App header</div>,
}))
vi.mock('./menu/app-side-nav', () => ({
  default: () => <nav>Side nav</nav>,
}))
vi.mock('@/src/components/contexts/theme', () => ({
  default: () => ({ currentTheme: 'light' }),
  ThemeProvider: ({ children }: { children: React.ReactNode }) => children,
}))
vi.mock('@/src/components/contexts/menu-toggle', () => ({
  MenuToggleProvider: ({ children }: { children: React.ReactNode }) => children,
}))
vi.mock('@/src/components/contexts/auth', () => ({
  AuthProvider: ({ children }: { children: React.ReactNode }) => children,
}))
vi.mock('@/src/components/contexts/messaging', () => ({
  MessageProvider: ({ children }: { children: React.ReactNode }) => children,
}))
vi.mock('@/src/components/contexts/elevation', () => ({
  ElevationProvider: ({ children }: { children: React.ReactNode }) => children,
  ElevationPage: ({ children }: { children: React.ReactNode }) => children,
}))
vi.mock('../login/page', () => ({
  default: () => <div>Login page</div>,
}))
vi.mock('../logout/page', () => ({
  default: () => <div>Logout page</div>,
}))
vi.mock('../setup/page', () => ({
  default: () => <div>Setup page</div>,
}))

import React from 'react'
import { act, render, screen } from '@testing-library/react'
import AuthGate from './auth-gate'

const renderGate = () =>
  render(
    <AuthGate>
      <div>Page content</div>
    </AuthGate>,
  )

describe('AuthGate', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockNavigate.mockReset()
    mockTakeReturnUrl.mockReturnValue(null)
    window.history.replaceState(null, '', '/')
    sessionStorage.clear()
  })

  it.each(['/', '/oauth/consent?request=abc123', '/ppm/projects/12?tab=tasks'])(
    'sends a signed-out visitor from %s to login with a full load',
    (url) => {
      // Arrange
      mockSignedIn = false
      window.history.replaceState(null, '', url)
      mockPathname = window.location.pathname
      mockNavigate.mockImplementation(() => {
        expect(sessionStorage.getItem('wayd.returnUrl')).toBe(
          url === '/' ? null : url,
        )
      })

      // Act
      renderGate()

      // Assert
      expect(mockNavigate).toHaveBeenCalledWith('/login')
      expect(sessionStorage.getItem('wayd.returnUrl')).toBe(
        url === '/' ? null : url,
      )
      expect(screen.queryByText('Login page')).not.toBeInTheDocument()
      expect(screen.queryByText('Page content')).not.toBeInTheDocument()
    },
  )

  it('offers a link to sign in while the redirect is under way', () => {
    // Arrange
    mockSignedIn = false
    mockPathname = '/ppm/projects'

    // Act
    renderGate()

    // Assert
    expect(screen.getByText('Redirecting to sign in…')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute(
      'href',
      '/login',
    )
  })

  it('sends a signed-in tab to login when another tab signs out', () => {
    // Arrange
    mockSignedIn = true
    window.history.replaceState(null, '', '/ppm/projects/12?tab=tasks')
    mockPathname = window.location.pathname
    renderGate()
    expect(screen.getByText('Page content')).toBeInTheDocument()

    // Act
    mockSignedIn = false
    act(() => {
      window.dispatchEvent(
        new StorageEvent('storage', { key: 'wayd.local.token' }),
      )
    })

    // Assert
    expect(mockNavigate).toHaveBeenCalledWith('/login')
    expect(sessionStorage.getItem('wayd.returnUrl')).toBe(
      '/ppm/projects/12?tab=tasks',
    )
    expect(screen.queryByText('Page content')).not.toBeInTheDocument()
  })

  it.each([
    ['/login', 'Login page'],
    ['/logout', 'Logout page'],
    ['/setup', 'Setup page'],
  ])(
    'renders %s without redirecting or replacing a saved destination',
    (path, page) => {
      // Arrange
      mockSignedIn = false
      mockPathname = path
      window.history.replaceState(null, '', path)
      sessionStorage.setItem('wayd.returnUrl', '/ppm/projects/12?tab=tasks')

      // Act
      renderGate()

      // Assert
      expect(screen.getByText(page)).toBeInTheDocument()
      expect(mockNavigate).not.toHaveBeenCalled()
      expect(sessionStorage.getItem('wayd.returnUrl')).toBe(
        '/ppm/projects/12?tab=tasks',
      )
    },
  )

  it('renders the consent page without the app shell for a signed-in user', () => {
    // Arrange
    mockSignedIn = true
    mockPathname = '/oauth/consent'

    // Act
    renderGate()

    // Assert
    expect(screen.getByText('Page content')).toBeInTheDocument()
    expect(screen.queryByText('App header')).not.toBeInTheDocument()
    expect(screen.queryByText('Side nav')).not.toBeInTheDocument()
    expect(mockNavigate).not.toHaveBeenCalled()
  })

  it('drops a stored return URL on a shell-free page without navigating to it', () => {
    // Arrange
    mockSignedIn = true
    mockPathname = '/oauth/consent'
    mockTakeReturnUrl.mockReturnValue('/oauth/consent?request=old')

    // Act
    renderGate()

    // Assert
    expect(mockTakeReturnUrl).toHaveBeenCalled()
    expect(mockReplace).not.toHaveBeenCalled()
  })

  it('renders any other page inside the app shell and returns to a stored page', () => {
    // Arrange
    mockSignedIn = true
    mockPathname = '/ppm/projects'
    mockTakeReturnUrl.mockReturnValue('/ppm/projects/12?tab=tasks')

    // Act
    renderGate()

    // Assert
    expect(screen.getByText('Page content')).toBeInTheDocument()
    expect(screen.getByText('App header')).toBeInTheDocument()
    expect(mockReplace).toHaveBeenCalledWith('/ppm/projects/12?tab=tasks')
  })
})
