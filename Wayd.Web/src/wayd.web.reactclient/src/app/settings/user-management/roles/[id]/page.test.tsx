import React, { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import RoleDetailsPage from './page'

// notFound is asserted; the section comes from the query string.
vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    notFound: vi.fn(),
    usePathname: () => '/settings/user-management/roles/r-3',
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

// An administrator who may manage roles.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({
      hasPermissionClaim: (claim: string) =>
        claim === 'Permissions.Roles.Manage',
    }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Shows the record's name and its default section, so a test can tell the record from the skeleton.
vi.mock(import('@/src/components/common/record'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    RecordLayout: ({
      record,
      children,
    }: {
      record: { name: string }
      children: (section: string) => React.ReactNode
    }) => (
      <div>
        <div>{record.name}</div>
        {children('permissions')}
      </div>
    ),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common/record'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common/record')>),
}))

// The sections have suites of their own; here only what the page passes them matters.
vi.mock(import('../_components'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    Permissions: ({ isReloading }: { isReloading?: boolean }) => (
      <div>{isReloading ? 'Permissions held' : 'Permissions open'}</div>
    ),
    RoleUsersGrid: () => null,
  } satisfies Partial<
    Record<keyof typeof import('../_components'), unknown>
  > as unknown as Partial<typeof import('../_components')>),
}))

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the role</div>,
}))

let mockRoleQuery: {
  data?: unknown
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
} = {}
const mockRefetch = vi.fn()
// The role record under test, and how many users hold it.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetRoleQuery: () => ({
        isLoading: false,
        isFetching: false,
        ...mockRoleQuery,
        refetch: mockRefetch,
      }),
      useGetRoleUsersCountQuery: () => ({ data: 2 }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/roles-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/roles-api')
    >),
  }),
)

const role = {
  id: 'r-3',
  name: 'Delivery Lead',
  permissions: ['Permissions.Projects.View'],
}

const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={<div>Loading page</div>}>
        <RoleDetailsPage params={Promise.resolve({ id: 'r-3' })} />
      </Suspense>,
    ),
  )

describe('RoleDetailsPage', () => {
  beforeEach(() => {
    mockRoleQuery = { data: role }
    vi.mocked(notFound).mockClear()
    mockRefetch.mockClear()
  })

  it('shows the role', async () => {
    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Delivery Lead')).toBeInTheDocument()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers a retry for %s, without the server text', async (_, error) => {
    // Arrange
    mockRoleQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Failed to load the role')).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(notFound).not.toHaveBeenCalled()
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockRoleQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it('shows the skeleton, not the error, while a retry runs', async () => {
    // Arrange — RTK Query reports loading again while retrying a load that
    // never returned data, and keeps the error until it settles.
    mockRoleQuery = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the role')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('offers a retry rather than the earlier copy when a refetch fails', async () => {
    // Arrange — Manage Permissions would otherwise open on the copy from before the failure.
    mockRoleQuery = { data: role, error: refused({ status: 500 }) }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(screen.queryByText('Delivery Lead')).not.toBeInTheDocument()
  })

  it('shows the skeleton while retrying a failed refetch', async () => {
    // Arrange
    mockRoleQuery = {
      data: role,
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the role')).toBeInTheDocument()
  })

  it('holds the permission editor while the role reloads', async () => {
    // Arrange
    mockRoleQuery = { data: role, isFetching: true }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Permissions held')).toBeInTheDocument()
  })

  it('opens the permission editor on a role that has loaded', async () => {
    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Permissions open')).toBeInTheDocument()
  })
})
