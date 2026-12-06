import React, { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import { OidcProviderDto } from '@/src/services/api/wayd.schemas'
import OidcProviderDetailsPage from './page'

const mockRefetch = vi.fn()
let mockProviderQuery: {
  data?: OidcProviderDto
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

// notFound is asserted; the rest is what the page reads to route.
vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    notFound: vi.fn(),
    useRouter: () => ({ push: vi.fn(), replace: vi.fn() }),
    useSearchParams: () => new URLSearchParams(),
  } satisfies Partial<
    Record<keyof typeof import('next/navigation'), unknown>
  > as unknown as Partial<typeof import('next/navigation')>),
}))

// Every permission held, so the page's own gating is not in the way.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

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

// The provider as the test sets it; the activity queries never run here.
vi.mock(
  import('@/src/store/features/user-management/oidc-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetOidcProviderQuery: () => ({
        isLoading: false,
        isFetching: false,
        ...mockProviderQuery,
        refetch: mockRefetch,
      }),
      useGetOidcProviderActivitiesQuery: () => ({}),
      useLazyGetOidcProviderActivitiesQuery: () => [vi.fn()],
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

// The activity log has suites of its own.
vi.mock(
  import('@/src/components/common/activities'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useActivityLog: () => ({ timelineProps: {} }),
      ActivityLogTimeline: () => null,
      ActivityLogExportButton: () => null,
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/activities'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/activities')
    >),
  }),
)

// Shows the record's name and its overview, which is all these tests read.
vi.mock(import('@/src/components/common/record'), async (importOriginal) => ({
  ...(await importOriginal()),
  RecordLayout: (({
    record,
    children,
  }: {
    record: { name: string }
    children: (section: string) => React.ReactNode
  }) => (
    <div>
      <h1>{record.name}</h1>
      {children('overview')}
    </div>
  )) as unknown as typeof import('@/src/components/common/record').RecordLayout,
}))

// The provider's own panels have suites of their own.
vi.mock(import('../_components'), async (importOriginal) => ({
  ...(await importOriginal()),
  OidcProviderDetails: (() => (
    <div>Provider details</div>
  )) as unknown as typeof import('../_components').OidcProviderDetails,
}))

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the provider</div>,
}))

const provider = {
  id: 'p-7',
  name: 'okta',
  displayName: 'Okta',
  providerType: 'GenericOidc',
  isEnabled: true,
} as OidcProviderDto

const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={<div>Suspended</div>}>
        <OidcProviderDetailsPage params={Promise.resolve({ id: 'p-7' })} />
      </Suspense>,
    ),
  )

describe('OidcProviderDetailsPage', () => {
  beforeEach(() => {
    vi.mocked(notFound).mockClear()
    mockRefetch.mockClear()
    mockProviderQuery = { data: provider }
  })

  it('shows the provider', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    expect(screen.getByRole('heading', { name: 'Okta' })).toBeInTheDocument()
    expect(screen.getByText('Provider details')).toBeInTheDocument()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers a retry for %s, without the server text', async (_, error) => {
    // Arrange
    mockProviderQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the identity provider'),
    ).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(notFound).not.toHaveBeenCalled()
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockProviderQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it('shows the loading skeleton, not the error, while a retry runs', async () => {
    // Arrange — RTK Query reports loading again while retrying a load that
    // never returned data, and keeps the error until it settles.
    mockProviderQuery = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the provider')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('offers a retry rather than the earlier copy when a refetch fails', async () => {
    // Arrange
    mockProviderQuery = { data: provider, error: refused({ status: 500 }) }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(
      screen.queryByRole('heading', { name: 'Okta' }),
    ).not.toBeInTheDocument()
  })

  it('shows the loading skeleton while retrying a failed refetch', async () => {
    // Arrange
    mockProviderQuery = {
      data: provider,
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the provider')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('shows the loading skeleton when there is no provider and no error', async () => {
    // Arrange
    mockProviderQuery = {}

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the provider')).toBeInTheDocument()
    expect(notFound).not.toHaveBeenCalled()
  })
})
