import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'

// --- Mocks ---

const mockReplace = vi.fn()

vi.mock('next/navigation', () => ({
  useRouter: () => ({ replace: mockReplace }),
}))

vi.mock(import('@/src/services/auth-storage'), async (importOriginal) => ({
  ...(await importOriginal()),
  isAuthActive: () => false,
  setRememberMe: vi.fn(),
  storeAuth: vi.fn(),
}))

vi.mock(import('@/src/services/api/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  authLogin: vi.fn(),
  authExchange: vi.fn(),
}))

// Mocked beneath the real oidc-client-registry, so a test can tell whether the
// page builds a client for an identity provider.
vi.mock('oidc-client-ts', () => ({
  UserManager: vi.fn().mockImplementation(function () {
    return {
      signinRedirect: vi.fn(),
      signinRedirectCallback: vi.fn(),
      signinSilent: vi.fn(),
      signoutRedirect: vi.fn(),
    }
  }),
  WebStorageStateStore: vi.fn(),
  InMemoryWebStorage: vi.fn(),
}))

const mockNavigate = vi.fn()
const mockTakeReturnUrl = vi.fn()

vi.mock('@/src/utils/window-utils', () => ({
  navigateWithFullReload: (url: string) => mockNavigate(url),
}))

vi.mock('@/src/utils/return-url', () => ({
  takeReturnUrl: () => mockTakeReturnUrl(),
}))

// Controlled return for the auth providers hook
const mockUseGetAuthProvidersQuery = vi.fn()

vi.mock('@/src/store/features/common/auth-providers-api', () => ({
  useGetAuthProvidersQuery: () => mockUseGetAuthProvidersQuery(),
}))

// Imports after mocks
import LoginPage from './page'
import { UserManager } from 'oidc-client-ts'
import { storeAuth } from '@/src/services/auth-storage'
import { authExchange, authLogin } from '@/src/services/api/auth'
import type { ApiResponseError } from '@/src/services/api-fetch'
import { refused } from '@/src/services/api-response-error-test-utils'

const entraProvider = {
  name: 'MicrosoftEntraId',
  displayName: 'Microsoft Entra ID',
  providerType: 'MicrosoftEntraId',
  authority: 'https://login.microsoftonline.com/common/v2.0',
  clientId: 'test-client-id',
  scopes: ['openid', 'profile'],
}

describe('LoginPage provider gating', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    // The login page reads the URL's fragment to detect a redirect callback
    // (#code=). The test URL carries none, which is exactly what we want for
    // the "not a redirect" case.
  })

  it('hides OIDC buttons and shows local form when no OIDC providers', async () => {
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: true, oidc: [] },
      isLoading: false,
    })

    render(<LoginPage />)

    await waitFor(() => {
      expect(screen.queryByText('Microsoft Entra ID')).not.toBeInTheDocument()
    })

    expect(screen.getByPlaceholderText('Email')).toBeInTheDocument()
    expect(screen.getByPlaceholderText('Password')).toBeInTheDocument()
  })

  it('shows OIDC provider buttons when providers are returned', async () => {
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: false, oidc: [entraProvider] },
      isLoading: false,
    })

    render(<LoginPage />)

    await waitFor(() => {
      expect(screen.getByText('Microsoft Entra ID')).toBeInTheDocument()
    })
  })

  it('shows both tabs when OIDC providers and local are enabled', async () => {
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: true, oidc: [entraProvider] },
      isLoading: false,
    })

    render(<LoginPage />)

    await waitFor(() => {
      expect(
        screen.getByRole('button', { name: 'Sign in' }),
      ).toBeInTheDocument()
      expect(
        screen.getByRole('button', { name: 'Email & Password' }),
      ).toBeInTheDocument()
    })
  })

  it('defaults to OIDC tab when providers are available', async () => {
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: true, oidc: [entraProvider] },
      isLoading: false,
    })

    render(<LoginPage />)

    await waitFor(() => {
      expect(screen.getByText('Microsoft Entra ID')).toBeInTheDocument()
    })
    // Local form should not be visible initially
    expect(screen.queryByPlaceholderText('Email')).not.toBeInTheDocument()
  })

  it('contacts no identity provider on load, even after an earlier SSO sign-in', async () => {
    // Arrange
    localStorage.setItem('wayd.oidc.lastProvider', entraProvider.name)
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: true, oidc: [entraProvider] },
      isLoading: false,
    })

    // Act
    render(<LoginPage />)

    // Assert
    await waitFor(() => {
      expect(screen.getByText('Microsoft Entra ID')).toBeInTheDocument()
    })
    expect(screen.queryByText('Completing sign-in…')).not.toBeInTheDocument()
    expect(UserManager).not.toHaveBeenCalled()
  })

  it('shows local form while the providers query is loading', () => {
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: undefined,
      isLoading: true,
    })

    render(<LoginPage />)

    expect(screen.queryByText('Microsoft Entra ID')).not.toBeInTheDocument()
    expect(screen.getByPlaceholderText('Email')).toBeInTheDocument()
  })

  it('keeps OIDC buttons hidden when providers query fails (local fallback)', async () => {
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: true,
    })

    render(<LoginPage />)

    await waitFor(() => {
      expect(screen.queryByText('Microsoft Entra ID')).not.toBeInTheDocument()
    })

    expect(screen.getByPlaceholderText('Email')).toBeInTheDocument()
    expect(screen.getByPlaceholderText('Password')).toBeInTheDocument()
  })
})

describe('LoginPage return to the requested page', () => {
  const RETURN_PATH = '/oauth/consent?request=handle-abc123'

  beforeEach(() => {
    vi.clearAllMocks()
    window.history.replaceState(
      null,
      '',
      '/oauth/consent?request=handle-abc123',
    )
  })

  afterEach(() => {
    window.history.replaceState(null, '', '/')
  })

  it.each([
    [RETURN_PATH, RETURN_PATH],
    [null, '/'],
  ])(
    'after a local sign-in, goes to the stored page (%s), else home',
    async (stored, expected) => {
      // Arrange
      mockUseGetAuthProvidersQuery.mockReturnValue({
        data: { local: true, oidc: [] },
        isLoading: false,
      })
      vi.mocked(authLogin).mockResolvedValue({ token: 't' } as never)
      mockTakeReturnUrl.mockReturnValue(stored)
      render(<LoginPage />)

      // Act
      fireEvent.change(screen.getByPlaceholderText('Email'), {
        target: { value: 'pat@acme.example' },
      })
      fireEvent.change(screen.getByPlaceholderText('Password'), {
        target: { value: 'correct horse' },
      })
      fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))

      // Assert
      await waitFor(() => expect(mockNavigate).toHaveBeenCalledWith(expected))
      expect(storeAuth).toHaveBeenCalledWith({ token: 't' })
    },
  )

  it('after a Microsoft sign-in callback, goes to the stored page', async () => {
    // Arrange
    window.history.replaceState(null, '', '/login#code=c1&state=s1')
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: false, oidc: [entraProvider] },
      isLoading: false,
    })
    sessionStorage.setItem('wayd.oidc.chosenProvider', entraProvider.name)
    vi.mocked(UserManager).mockImplementationOnce(function () {
      return {
        signinRedirectCallback: vi
          .fn()
          .mockResolvedValue({ access_token: 'entra-token' }),
        removeUser: vi.fn().mockResolvedValue(undefined),
      } as never
    })
    vi.mocked(authExchange).mockResolvedValue({ token: 't' } as never)
    mockTakeReturnUrl.mockReturnValue(RETURN_PATH)

    // Act
    render(<LoginPage />)

    // Assert
    await waitFor(() => expect(mockNavigate).toHaveBeenCalledWith(RETURN_PATH))
    expect(storeAuth).toHaveBeenCalledWith({ token: 't' })
  })
})

describe('LoginPage rate-limited sign-in', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('tells the user how long to wait, rather than reporting a server fault', async () => {
    // Arrange — what the generated client throws for a 429
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: true, oidc: [] },
      isLoading: false,
    })
    const refused: ApiResponseError = {
      kind: 'api-response',
      status: 429,
      url: '/api/auth/login',
      headers: { 'retry-after': '42' },
      title: 'Too Many Requests',
      detail: 'Too many requests. Try again in 42 seconds.',
    }
    vi.mocked(authLogin).mockRejectedValue(refused)
    render(<LoginPage />)

    // Act
    fireEvent.change(screen.getByPlaceholderText('Email'), {
      target: { value: 'pat@acme.example' },
    })
    fireEvent.change(screen.getByPlaceholderText('Password'), {
      target: { value: 'correct horse' },
    })
    // In act: vitest.setup.dom stubs MessageChannel, so React commits the handler's
    // state updates, made after the awaited sign-in, only inside act.
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))
    })

    // Assert
    expect(
      await screen.findByText('Too many requests. Try again in 42 seconds.'),
    ).toBeInTheDocument()
    expect(
      screen.queryByText('An unexpected server error occurred.'),
    ).not.toBeInTheDocument()
  })
})

describe('LoginPage failed password sign-in', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  const signIn = async () => {
    fireEvent.change(screen.getByPlaceholderText('Email'), {
      target: { value: 'pat@acme.example' },
    })
    fireEvent.change(screen.getByPlaceholderText('Password'), {
      target: { value: 'not the password' },
    })
    // In act, for the reason given on the rate-limited sign-in test.
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))
    })
  }

  it.each([
    [
      "a 401 shows the server's refusal, which is the same for every account",
      refused({
        status: 401,
        detail:
          'Invalid credentials, or the account is temporarily locked after too many attempts. Try again later.',
      }),
      'Invalid credentials, or the account is temporarily locked after too many attempts. Try again later.',
    ],
    [
      "a 401 with no detail shows the page's refusal",
      refused({ status: 401 }),
      'Invalid email or password.',
    ],
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The request was malformed.' }),
      'The request was malformed.',
    ],
    [
      'a 422 shows its messages, as no field is marked',
      refused({
        status: 422,
        detail: 'See the errors property for details.',
        errors: { UserName: ['User name is required.'] },
      }),
      'User name is required.',
    ],
    [
      "a 500 shows the page's message, not the server text",
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Unable to sign in. Please try again.',
    ],
    [
      "a network failure shows the page's message, not the browser text",
      new TypeError('Failed to fetch'),
      'Unable to sign in. Please try again.',
    ],
  ])('stays on the page: %s', async (_, failure, shown) => {
    // Arrange
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: true, oidc: [] },
      isLoading: false,
    })
    vi.mocked(authLogin).mockRejectedValue(failure)
    render(<LoginPage />)

    // Act
    await signIn()

    // Assert
    expect(await screen.findByText(shown)).toBeInTheDocument()
    expect(storeAuth).not.toHaveBeenCalled()
    expect(mockNavigate).not.toHaveBeenCalled()
    expect(screen.getByRole('button', { name: 'Sign in' })).toBeEnabled()
  })
})

describe('LoginPage rate-limited identity-provider sign-in', () => {
  afterEach(() => {
    window.history.replaceState(null, '', '/')
  })

  it('tells the user how long to wait when the exchange is refused', async () => {
    // Arrange — back from the provider, with the exchange refused by its limit
    vi.clearAllMocks()
    window.history.replaceState(null, '', '/login#code=c1&state=s1')
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: false, oidc: [entraProvider] },
      isLoading: false,
    })
    sessionStorage.setItem('wayd.oidc.chosenProvider', entraProvider.name)
    vi.mocked(UserManager).mockImplementationOnce(function () {
      return {
        signinRedirectCallback: vi
          .fn()
          .mockResolvedValue({ access_token: 'entra-token' }),
        removeUser: vi.fn().mockResolvedValue(undefined),
      } as never
    })
    const refused: ApiResponseError = {
      kind: 'api-response',
      status: 429,
      url: '/api/auth/exchange',
      headers: { 'retry-after': '17' },
      detail: 'Too many requests. Try again in 17 seconds.',
    }
    vi.mocked(authExchange).mockRejectedValue(refused)

    // Act — in act, for the reason given on the password sign-in test
    await act(async () => {
      render(<LoginPage />)
      await new Promise((resolve) => setTimeout(resolve, 0))
    })

    // Assert
    expect(
      await screen.findByText('Too many requests. Try again in 17 seconds.'),
    ).toBeInTheDocument()
    expect(storeAuth).not.toHaveBeenCalled()
  })
})

describe('LoginPage provider sign-out', () => {
  // A provider no other test signs in with, so the registry builds a fresh
  // client for it from the mock below.
  const oktaProvider = {
    ...entraProvider,
    name: 'Okta',
    displayName: 'Okta',
    providerType: 'Generic',
    authority: 'https://acme.okta.example',
  }

  beforeEach(() => {
    vi.clearAllMocks()
    // Drops a one-off client an earlier test queued but never used, its
    // provider's client already being cached.
    vi.mocked(UserManager).mockReset()
  })

  afterEach(() => {
    window.history.replaceState(null, '', '/')
  })

  it('ends the session with the provider the URL names', async () => {
    // Arrange
    window.history.replaceState(null, '', '/login?signout=Okta')
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: false, oidc: [oktaProvider] },
      isLoading: false,
    })
    const signout = vi.fn().mockResolvedValue(undefined)
    vi.mocked(UserManager).mockImplementationOnce(function () {
      return { signoutRedirect: signout } as never
    })

    // Act
    render(<LoginPage />)

    // Assert
    await waitFor(() => expect(signout).toHaveBeenCalledTimes(1))
    expect(screen.getByText('Signing out…')).toBeInTheDocument()
  })

  it('returns to the sign-in form when the provider is not configured', async () => {
    // Arrange
    window.history.replaceState(null, '', '/login?signout=Removed')
    mockUseGetAuthProvidersQuery.mockReturnValue({
      data: { local: true, oidc: [oktaProvider] },
      isLoading: false,
    })

    // Act
    render(<LoginPage />)

    // Assert
    await waitFor(() => expect(mockReplace).toHaveBeenCalledWith('/login'))
  })
})
