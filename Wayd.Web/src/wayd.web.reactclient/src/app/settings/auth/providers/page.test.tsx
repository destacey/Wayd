import React from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import OidcProvidersPage from './page'

const mockError = vi.fn()
const mockTestDiscovery = vi.fn()
let mockProvidersError: unknown

// Every permission held, so the row actions and Test show.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the page shows; the rest of the message API is unused.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: vi.fn() }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

// The page itself, not its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: React.ComponentType<any>) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
}))

// The document title is not under test.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

// One provider, or the failure the test sets, and the discovery test.
vi.mock(
  import('@/src/store/features/user-management/oidc-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetOidcProvidersQuery: () => ({
        data: mockProvidersError
          ? undefined
          : [
              {
                id: 'p-7',
                name: 'okta',
                displayName: 'Okta',
                providerType: 'GenericOidc',
                authority: 'https://login.example.com',
                isEnabled: true,
              },
            ],
        error: mockProvidersError,
        isLoading: false,
        refetch: vi.fn(),
      }),
      useTestOidcProviderDiscoveryMutation: () => [mockTestDiscovery],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/oidc-providers-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/oidc-providers-api')
    >),
  }),
)

describe('OidcProvidersPage', () => {
  beforeEach(() => {
    mockError.mockClear()
    mockTestDiscovery.mockReset()
    mockProvidersError = undefined
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The request was not valid.' }),
      'The request was not valid.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while loading identity providers.',
    ],
  ])('says why the list failed to load: %s', async (_, error, shown) => {
    // Arrange
    mockProvidersError = error

    // Act
    await act(async () => {
      render(<OidcProvidersPage />)
    })

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(shown)
  })

  it('marks a refused discovery test failed, giving the reason', async () => {
    // Arrange
    mockTestDiscovery.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({ status: 400, detail: 'The provider is disabled.' }),
        ),
    })
    await act(async () => {
      render(<OidcProvidersPage />)
    })

    // Act
    await userEvent.click(await screen.findByRole('button', { name: 'Test' }))

    // Assert
    expect(mockTestDiscovery).toHaveBeenCalledWith('p-7')
    await userEvent.hover(await screen.findByText('Failed'))
    expect(
      await screen.findByText('The provider is disabled.'),
    ).toBeInTheDocument()
  })
})
