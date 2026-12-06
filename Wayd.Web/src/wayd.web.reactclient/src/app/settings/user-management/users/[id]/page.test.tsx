import React, { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import UserDetailsPage from './page'

// notFound is asserted; the section comes from the query string.
vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    notFound: vi.fn(),
    usePathname: () => '/settings/user-management/users/u-7',
    useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
    useSearchParams: () => new URLSearchParams(),
  } satisfies Partial<
    Record<keyof typeof import('next/navigation'), unknown>
  > as unknown as Partial<typeof import('next/navigation')>),
}))

// The page is rendered bare; authorization has suites of its own.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    authorizePage: (Component: React.ComponentType<any>) => Component,
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/hoc'), unknown>
  > as unknown as Partial<typeof import('@/src/components/hoc')>),
}))

// An administrator who may change users but not their roles.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({
      hasPermissionClaim: (claim: string) =>
        claim === 'Permissions.Users.Update',
      user: { username: 'admin@example.com' },
    }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Shows the record's name and the open section, so a test can tell the record from the skeleton.
vi.mock(import('@/src/components/common/record'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    RecordLayout: ({ record }: { record: { name: string } }) => (
      <div>{record.name}</div>
    ),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common/record'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common/record')>),
}))

// The Activity section reads the store; it is closed in these tests.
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

// No other providers to move the user to.
vi.mock(
  import('@/src/store/features/common/auth-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetAuthProvidersQuery: () => ({ data: { oidc: [] } }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/auth-providers-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/auth-providers-api')
    >),
  }),
)

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the user</div>,
}))

let mockUserQuery: {
  data?: unknown
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
} = {}
const mockRefetch = vi.fn()
// The user record under test; the activity queries never run.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetUserQuery: () => ({
        isLoading: false,
        isFetching: false,
        ...mockUserQuery,
        refetch: mockRefetch,
      }),
      useGetUserActivitiesQuery: () => ({}),
      useLazyGetUserActivitiesQuery: () => [vi.fn()],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/users-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/users-api')
    >),
  }),
)

const user = {
  id: 'u-7',
  userName: 'ada@example.com',
  firstName: 'Ada',
  lastName: 'Lovelace',
  email: 'ada@example.com',
  isActive: true,
  loginProvider: 'Wayd',
  hasActiveIdentity: true,
  roles: [],
}

const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={<div>Loading page</div>}>
        <UserDetailsPage params={Promise.resolve({ id: 'u-7' })} />
      </Suspense>,
    ),
  )

describe('UserDetailsPage', () => {
  beforeEach(() => {
    mockUserQuery = { data: user }
    vi.mocked(notFound).mockClear()
    mockRefetch.mockClear()
  })

  it('shows the user', async () => {
    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Ada Lovelace')).toBeInTheDocument()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers a retry for %s, without the server text', async (_, error) => {
    // Arrange
    mockUserQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Failed to load the user')).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(notFound).not.toHaveBeenCalled()
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockUserQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it('shows the skeleton, not the error, while a retry runs', async () => {
    // Arrange — RTK Query reports loading again while retrying a load that
    // never returned data, and keeps the error until it settles.
    mockUserQuery = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the user')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('offers a retry rather than the earlier copy when a refetch fails', async () => {
    // Arrange — its dialogs would otherwise open on the copy from before the failure.
    mockUserQuery = { data: user, error: refused({ status: 500 }) }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(screen.queryByText('Ada Lovelace')).not.toBeInTheDocument()
  })

  it('shows the skeleton while retrying a failed refetch', async () => {
    // Arrange
    mockUserQuery = {
      data: user,
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the user')).toBeInTheDocument()
  })
})
