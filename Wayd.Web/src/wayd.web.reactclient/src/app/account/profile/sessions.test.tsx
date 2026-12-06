// Mocks must precede the import of the component under test.

const mockLogout = vi.fn()
const mockRevokeSession = vi.fn()
const mockRevokeAllSessions = vi.fn()
const mockRefetch = vi.fn()

let mockQueryState: {
  data?: unknown[]
  isLoading: boolean
  error?: unknown
} = { data: [], isLoading: false }

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
}))

// The real auth context reaches the OIDC client registry and the browser's
// location, neither of which belongs in a unit test of this tab.
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ logout: mockLogout }),
}))

vi.mock('@/src/store/features/user-management/user-sessions-api', () => ({
  useGetMySessionsQuery: () => ({ ...mockQueryState, refetch: mockRefetch }),
  useRevokeSessionMutation: () => [
    mockRevokeSession.mockReturnValue({ unwrap: () => Promise.resolve() }),
  ],
  useRevokeAllSessionsMutation: () => [
    mockRevokeAllSessions.mockReturnValue({ unwrap: () => Promise.resolve() }),
  ],
}))

import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
import { App } from 'antd'
import Sessions from './sessions'
import { asInstant } from '@/src/utils/instant'
import { refused } from '@/src/services/api-response-error-test-utils'

const session = (overrides: Record<string, unknown> = {}) => ({
  id: '11111111-1111-1111-1111-111111111111',
  deviceLabel: 'Chrome on Windows',
  ipAddress: '203.0.113.42',
  createdAt: asInstant('2026-03-01T12:00:00Z'),
  lastUsedAt: asInstant('2026-03-01T12:30:00Z'),
  expiresAt: asInstant('2026-03-08T12:00:00Z'),
  isCurrent: false,
  ...overrides,
})

describe('Sessions', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockQueryState = { data: [], isLoading: false }
  })

  it('states that personal access tokens are managed separately', () => {
    // Sign-out does not revoke PATs, and someone reviewing their sessions is
    // often worried about compromise — the wrong moment to leave that unsaid.

    // Arrange
    mockQueryState = { data: [session()], isLoading: false }

    // Act
    render(<Sessions />)

    // Assert
    expect(
      screen.getByText(/personal access tokens are managed separately/i),
    ).toBeInTheDocument()
  })

  it('warns that signing out is not immediate', () => {
    // Arrange
    mockQueryState = { data: [session()], isLoading: false }

    // Act
    render(<Sessions />)

    // Assert
    expect(screen.getByText(/up to an hour/i)).toBeInTheDocument()
  })

  it('marks the current session', () => {
    // Arrange
    mockQueryState = {
      data: [
        session({ isCurrent: true }),
        session({ id: '22222222-2222-2222-2222-222222222222' }),
      ],
      isLoading: false,
    }

    // Act
    render(<Sessions />)

    // Assert
    expect(screen.getByText('This device')).toBeInTheDocument()
  })

  it('renders a row per session', () => {
    // Arrange
    mockQueryState = {
      data: [
        session({ deviceLabel: 'Chrome on Windows' }),
        session({
          id: '22222222-2222-2222-2222-222222222222',
          deviceLabel: 'Safari on iPhone',
        }),
      ],
      isLoading: false,
    }

    // Act
    render(<Sessions />)

    // Assert
    expect(screen.getByText('Chrome on Windows')).toBeInTheDocument()
    expect(screen.getByText('Safari on iPhone')).toBeInTheDocument()
  })

  it('falls back to a placeholder when a session has no device label', () => {
    // Background and CLI sign-ins have no user agent; the row must stay usable.

    // Arrange
    mockQueryState = {
      data: [session({ deviceLabel: null })],
      isLoading: false,
    }

    // Act
    render(<Sessions />)

    // Assert
    expect(screen.getByText('Unknown device')).toBeInTheDocument()
  })

  describe('connected applications', () => {
    const connector = () =>
      session({
        id: '33333333-3333-3333-3333-333333333333',
        deviceLabel: 'Acme Assistant',
        clientId: 'https://tools.acme.example/oauth/client.json',
      })

    it('marks a connector session as a connected application with its client host', () => {
      // Arrange
      mockQueryState = { data: [connector()], isLoading: false }

      // Act
      render(<Sessions />)

      // Assert
      expect(screen.getByText('Acme Assistant')).toBeInTheDocument()
      expect(screen.getByText('Connected application')).toBeInTheDocument()
      expect(screen.getByText('tools.acme.example')).toBeInTheDocument()
    })

    it('does not mark a browser session as a connected application', () => {
      // Arrange
      mockQueryState = { data: [session({ clientId: null })], isLoading: false }

      // Act
      render(<Sessions />)

      // Assert
      expect(
        screen.queryByText('Connected application'),
      ).not.toBeInTheDocument()
    })

    it('disconnects a connector through the row action', async () => {
      // Arrange
      mockQueryState = { data: [connector()], isLoading: false }
      render(
        <App>
          <Sessions />
        </App>,
      )

      // Act
      fireEvent.click(screen.getByRole('button', { name: 'Session actions' }))
      fireEvent.click(await screen.findByText('Disconnect'))
      const dialog = await screen.findByRole('dialog')
      fireEvent.click(
        within(dialog).getByRole('button', { name: 'Disconnect' }),
      )

      // Assert
      expect(
        within(dialog).getByText(/tools\.acme\.example/),
      ).toBeInTheDocument()
      await waitFor(() =>
        expect(mockRevokeSession).toHaveBeenCalledWith(
          '33333333-3333-3333-3333-333333333333',
        ),
      )
      expect(mockLogout).not.toHaveBeenCalled()
    })
  })

  it('disables sign-out-everywhere when there are no sessions', () => {
    // Arrange
    mockQueryState = { data: [], isLoading: false }

    // Act
    render(<Sessions />)

    // Assert
    expect(
      screen.getByRole('button', { name: /sign out of all devices/i }),
    ).toBeDisabled()
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'Sessions are unavailable.' }),
      'Sessions are unavailable.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Please try again.',
    ],
  ])(
    'offers a retry, not an empty list, when the sessions fail to load: %s',
    (_, error, shown) => {
      // Arrange
      mockQueryState = { data: undefined, isLoading: false, error }
      render(<Sessions />)

      // Act
      fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(screen.getByText(/unable to load sessions/i)).toBeInTheDocument()
      expect(screen.getByText(shown)).toBeInTheDocument()
      expect(screen.queryByText('No active sessions found.')).toBeNull()
      expect(mockRefetch).toHaveBeenCalledTimes(1)
    },
  )
})
